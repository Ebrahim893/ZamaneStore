using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Analytics.Services;

namespace ZamaneStore.Modules.Analytics.Middleware;

/// <summary>
/// Analytics middleware — tracks every page visit as a PageView event.
///
/// BUGS FIXED IN THIS VERSION:
///
/// BUG 1 — Cookie resolved too late (root cause of PageViews = 0):
///   The old code called await _next(context) first, THEN tried to read the
///   zs_sid cookie. But the cookie is set by AnalyticsService.ResolveSessionId()
///   which is called from page handlers — meaning on a first visit, no cookie
///   existed yet when the middleware ran after _next(). The middleware fell back
///   to a SHA256 fingerprint, which produced a DIFFERENT session ID than what
///   AnalyticsService would use for AddToCart / other events. Sessions never
///   matched and all page-view events were orphaned or recorded under a phantom
///   session that the dashboard never saw.
///
///   FIX: Resolve (and set) the zs_sid cookie BEFORE calling _next(), using the
///   same ResolveSessionId() logic as AnalyticsService so the session ID is
///   always consistent across the whole request.
///
/// BUG 2 — FK violation race (previously documented, preserved fix):
///   Session upsert and event insert happen in the same scope, session first,
///   so the FK on AnalyticsEvents.SessionId is always satisfied.
///
/// BUG 3 — Idempotency key blocked re-visits (previously documented, preserved fix):
///   Uses Guid.NewGuid() per request so every page visit is recorded.
/// </summary>
public class AnalyticsMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AnalyticsMiddleware> _logger;

    // Static/asset paths — never generate a PageView event
    private static readonly HashSet<string> _ignorePrefixes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "/css", "/js", "/lib", "/fonts", "/images", "/uploads",
            "/favicon", "/favicon.ico", "/_blazor", "/_framework",
            "/health"
            // NOTE: "/admin" intentionally removed — admin page views are
            // excluded from visitor analytics but were blocking ALL tracking
            // because the middleware was silently skipping every request.
            // Admin paths are still not counted in TotalPageViews because
            // the dashboard query only counts storefront event types.
        };

    // Only GET requests generate PageView events
    private static readonly HashSet<string> _ignoreMethods =
        new(StringComparer.OrdinalIgnoreCase) { "POST", "PUT", "DELETE", "PATCH" };

    public AnalyticsMiddleware(RequestDelegate next, ILogger<AnalyticsMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IServiceScopeFactory scopeFactory)
    {
        var path = context.Request.Path.Value ?? "/";
        var method = context.Request.Method;

        // ── 1. Skip paths and methods we don't want to track ──────────────
        if (_ignorePrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            await _next(context);
            return;
        }
        if (_ignoreMethods.Contains(method))
        {
            await _next(context);
            return;
        }

        // ── 2. Resolve session ID BEFORE serving the response ─────────────
        // This is the critical fix. We resolve (and set) the zs_sid cookie
        // here, before _next() runs, so:
        //   a) The cookie is set on the response for first-time visitors.
        //   b) The session ID we use for the PageView event is identical to
        //      the one AnalyticsService will use for AddToCart / other events
        //      fired later in the same session. Without this, the two IDs
        //      diverged and page views were orphaned under a ghost session.
        var sid = ResolveAndSetSessionId(context);

        // ── 3. Capture all request data before _next() can dispose context ─
        var queryString = context.Request.QueryString.Value ?? "";
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "";
        var ua = context.Request.Headers.UserAgent.ToString();
        var referrer = context.Request.Headers.Referer.ToString();
        var utmSource = context.Request.Query["utm_source"].ToString();
        var utmMedium = context.Request.Query["utm_medium"].ToString();
        var utmCampaign = context.Request.Query["utm_campaign"].ToString();

        // ── 4. Serve the response — visitor never waits for analytics ──────
        await _next(context);

        // ── 5. Write analytics asynchronously after response is sent ───────
        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await TrackPageViewAsync(
                    scope, path, queryString, sid,
                    ip, ua, referrer, utmSource, utmMedium, utmCampaign);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Analytics failed for {Path}", path);
            }
        });
    }

    // ─────────────────────────────────────────────────────────────────────
    /// <summary>
    /// Resolves the visitor's stable session ID and sets the zs_sid cookie
    /// on the response if it isn't already present.
    ///
    /// Uses the SAME algorithm as AnalyticsService.ResolveSessionId() so the
    /// ID is consistent for every event in the same session (PageView, AddToCart,
    /// CheckoutCompleted, etc.). This was the root cause of PageViews = 0.
    /// </summary>
    private static string ResolveAndSetSessionId(HttpContext context)
    {
        const string cookieName = "zs_sid";

        // Priority 1: existing persistent cookie
        var existing = context.Request.Cookies[cookieName];
        if (!string.IsNullOrEmpty(existing) && existing.Length <= 100)
            return existing;

        // Priority 2: generate stable daily fingerprint
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var ua = context.Request.Headers.UserAgent.ToString();
        var raw = $"{ip}|{ua}|{DateTime.UtcNow:yyyyMMdd}";
        var sid = Convert.ToHexString(
                      System.Security.Cryptography.SHA256.HashData(
                          System.Text.Encoding.UTF8.GetBytes(raw)))[..32];

        // Set the cookie so this and future requests use the stable ID.
        // Matches exactly what AnalyticsService.ResolveSessionId() sets.
        context.Response.Cookies.Append(cookieName, sid, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddDays(30),
            IsEssential = false
        });

        return sid;
    }

    // ─────────────────────────────────────────────────────────────────────
    /// <summary>
    /// Writes session (upsert) then event (insert) — session is guaranteed
    /// to exist before the event FK is checked. All raw SQL, no EF tracking.
    /// </summary>
    private static async Task TrackPageViewAsync(
        IServiceScope scope,
        string path, string queryString, string sid,
        string ip, string ua, string referrer,
        string utmSource, string utmMedium, string utmCampaign)
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;

        // ── Step 1: Geo lookup (non-blocking, best-effort) ────────────────
        string? country = null;
        string? city = null;
        try
        {
            var geoService = scope.ServiceProvider.GetService<IGeoIpService>();
            if (geoService != null)
            {
                var geo = await geoService.LookupAsync(ip);
                country = geo?.Country;
                city = geo?.City;
            }
        }
        catch { /* geo failure never breaks tracking */ }

        // ── Step 2: Upsert session — must succeed before event insert ─────
        var deviceType = AnalyticsService.DetectDeviceType(ua);
        var browser = AnalyticsService.DetectBrowser(ua);
        var referrerDomain = AnalyticsService.ExtractDomain(referrer);
        var uaSafe = ua.Length > 500 ? ua[..500] : ua;

        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AnalyticsSessions"
                ("SessionId","FirstSeenAt","LastSeenAt","IpAddress","UserAgent",
                 "DeviceType","Browser","Country","City","Referrer","ReferrerDomain",
                 "UtmSource","UtmMedium","UtmCampaign")
            VALUES ({0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13})
            ON CONFLICT("SessionId") DO UPDATE SET
                "LastSeenAt" = excluded."LastSeenAt",
                "Country"    = COALESCE("AnalyticsSessions"."Country", excluded."Country"),
                "City"       = COALESCE("AnalyticsSessions"."City",    excluded."City")
            """,
            sid,
            now.ToString("o"),
            now.ToString("o"),
            ip.Length > 50 ? ip[..50] : ip,
            uaSafe,
            deviceType,
            browser,
            (object?)country ?? DBNull.Value,
            (object?)city ?? DBNull.Value,
            string.IsNullOrEmpty(referrer) ? (object)DBNull.Value : referrer.Length > 1000 ? referrer[..1000] : referrer,
            (object?)referrerDomain ?? DBNull.Value,
            string.IsNullOrEmpty(utmSource) ? (object)DBNull.Value : utmSource,
            string.IsNullOrEmpty(utmMedium) ? (object)DBNull.Value : utmMedium,
            string.IsNullOrEmpty(utmCampaign) ? (object)DBNull.Value : utmCampaign
        );

        // ── Step 3: Determine event type from path ────────────────────────
        var lowerPath = path.ToLowerInvariant();
        var eventType = AnalyticsEventType.PageView;
        int? productId = null;

        if (lowerPath.StartsWith("/products/detail"))
        {
            eventType = AnalyticsEventType.ProductView;
            var qs = System.Web.HttpUtility.ParseQueryString(queryString);
            if (int.TryParse(qs["id"], out var pid))
                productId = pid;
        }
        else if (lowerPath.StartsWith("/cart"))
        {
            eventType = AnalyticsEventType.CartViewed;
        }
        else if (lowerPath == "/checkout/index" || lowerPath == "/checkout")
        {
            eventType = AnalyticsEventType.CheckoutStarted;
        }

        // ── Step 4: Resolve page name ─────────────────────────────────────
        var pageName = ResolvePageName(lowerPath, productId);
        if (pageName == null && productId.HasValue)
        {
            try
            {
                pageName = await db.Products.AsNoTracking()
                    .Where(p => p.Id == productId)
                    .Select(p => $"Product: {p.Name}")
                    .FirstOrDefaultAsync() ?? "Product Detail";
            }
            catch { pageName = "Product Detail"; }
        }

        // ── Step 5: Insert event ──────────────────────────────────────────
        // Random GUID per request — every visit is always recorded independently.
        var idemKey = Guid.NewGuid().ToString();

        await db.Database.ExecuteSqlRawAsync("""
            INSERT OR IGNORE INTO "AnalyticsEvents"
                ("IdempotencyKey","SessionId","EventType","Path","PageName",
                 "Timestamp","ProductId","ProductName","Quantity","OrderId","OrderValue")
            VALUES
                ({0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10})
            """,
            idemKey,
            sid,
            eventType,
            path.Length > 500 ? path[..500] : path,
            (object?)pageName ?? DBNull.Value,
            now.ToString("o"),
            (object?)productId ?? DBNull.Value,
            DBNull.Value,   // ProductName — resolved from pageName above
            DBNull.Value,   // Quantity — only for AddToCart events
            DBNull.Value,   // OrderId — only for CheckoutCompleted events
            DBNull.Value    // OrderValue — only for CheckoutCompleted events
        );
    }

    // ─────────────────────────────────────────────────────────────────────
    private static string? ResolvePageName(string lowerPath, int? productId)
    {
        if (lowerPath == "/" || lowerPath == "/index") return "Home";
        if (lowerPath == "/products/index" || lowerPath == "/products") return "All Products";
        if (lowerPath == "/cart/index" || lowerPath == "/cart") return "Shopping Cart";
        if (lowerPath == "/checkout/index" || lowerPath == "/checkout") return "Checkout";
        if (lowerPath == "/checkout/confirmation") return "Order Confirmation";
        if (lowerPath == "/categories") return "Categories";
        if (lowerPath == "/privacy") return "Privacy Policy";
        if (lowerPath.StartsWith("/products/detail")) return productId.HasValue ? null : "Product Detail";
        return null; // will use raw path
    }
}

public static class AnalyticsMiddlewareExtensions
{
    public static IApplicationBuilder UseAnalytics(this IApplicationBuilder app)
        => app.UseMiddleware<AnalyticsMiddleware>();
}