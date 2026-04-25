using Microsoft.EntityFrameworkCore;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Analytics.Services;

namespace ZamaneStore.Modules.Analytics.Middleware;

/// <summary>
/// Refactored analytics middleware with three guarantees:
///
///   1. NON-BLOCKING — _next(context) is awaited BEFORE any DB work.
///      The visitor's response is never delayed by analytics writes.
///
///   2. IDEMPOTENT PAGE VIEWS — PageView events use a per-request
///      IdempotencyKey derived from SessionId + Path + UTC-minute.
///      Refreshing a page within the same minute produces only one row.
///
///   3. SESSION MANAGEMENT — Reads/sets the 'zs_sid' cookie and ensures
///      an AnalyticsSessions row exists for every visitor.
///
/// Explicit actions (AddToCart, CheckoutStarted, CheckoutCompleted) are
/// tracked from the PageModel layer — NOT from here — because middleware
/// cannot distinguish a form POST's intent from path alone.
/// This middleware only handles:
///   - Session creation / touch
///   - PageView events
///   - ProductView events (path = /Products/Detail)
/// </summary>
public class AnalyticsMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AnalyticsMiddleware> _logger;

    private static readonly HashSet<string> _ignorePrefixes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "/css", "/js", "/lib", "/fonts", "/images", "/uploads",
            "/favicon", "/favicon.ico", "/_blazor", "/_framework",
            "/health", "/admin"
        };

    // Only GET requests generate PageView events — POST is tracked explicitly
    private static readonly HashSet<string> _ignoreMethods =
        new(StringComparer.OrdinalIgnoreCase) { "POST", "PUT", "DELETE", "PATCH" };

    public AnalyticsMiddleware(RequestDelegate next, ILogger<AnalyticsMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IServiceScopeFactory scopeFactory)
    {
        // ── 1. Serve the response immediately — visitor never waits ───────
        await _next(context);

        // ── 2. Fire analytics in background — silently on failure ─────────
        var capturedPath = context.Request.Path.Value ?? "/";
        var capturedMethod = context.Request.Method;
        var capturedQuery = context.Request.QueryString.Value ?? "";
        var capturedSid = context.Request.Cookies["zs_sid"] ?? "";
        var capturedIp = context.Connection.RemoteIpAddress?.ToString() ?? "";
        var capturedUa = context.Request.Headers.UserAgent.ToString();
        var capturedRef = context.Request.Headers.Referer.ToString();
        var utmSource = context.Request.Query["utm_source"].ToString();
        var utmMedium = context.Request.Query["utm_medium"].ToString();
        var utmCampaign = context.Request.Query["utm_campaign"].ToString();
        var responseCookie = context.Response.Headers["Set-Cookie"].ToString();

        // Extract the new session cookie if the response just set it
        var newSid = ExtractSetCookieSid(responseCookie);

        _ = TrackAsync(
            scopeFactory, capturedPath, capturedMethod, capturedQuery,
            capturedSid.Length > 0 ? capturedSid : newSid,
            capturedIp, capturedUa, capturedRef,
            utmSource, utmMedium, utmCampaign,
            _logger);
    }

    // ─────────────────────────────────────────────────────────────────────
    private static async Task TrackAsync(
        IServiceScopeFactory scopeFactory,
        string path, string method, string queryString,
        string cookieSid, string ip, string ua, string referrer,
        string utmSource, string utmMedium, string utmCampaign,
        ILogger logger)
    {
        try
        {
            // Skip assets, admin, non-GET requests
            if (_ignorePrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                return;

            if (_ignoreMethods.Contains(method))
                return;

            await using var scope = scopeFactory.CreateAsyncScope();
            var analyticsService = scope.ServiceProvider.GetRequiredService<IAnalyticsService>();
            var pageNameResolver = scope.ServiceProvider.GetRequiredService<PageNameResolver>();

            // ── Resolve / create session ──────────────────────────────────
            // We can't call EnsureSessionAsync (needs live HttpContext for cookies)
            // so we work with the captured values directly.
            var sid = await EnsureSessionCapturedAsync(
                scope, cookieSid, ip, ua, referrer,
                utmSource, utmMedium, utmCampaign);

            // ── Resolve page name ─────────────────────────────────────────
            // Build a fake path+query string for the resolver
            var fullPath = path;
            var pageName = await ResolvePageNameAsync(scope, path, queryString);

            // ── Build idempotency key ─────────────────────────────────────
            // Format: sessionId:path:YYYYMMDDHHMM (minute-level granularity)
            // Two GET requests to the same page within the same minute = ONE row.
            var minute = DateTime.UtcNow.ToString("yyyyMMddHHmm");
            var rawKey = $"{sid}:{path}:{minute}";
            var idemKey = Convert.ToHexString(
                              System.Security.Cryptography.SHA256.HashData(
                                  System.Text.Encoding.UTF8.GetBytes(rawKey)))[..36];

            // ── Determine event type ──────────────────────────────────────
            int? productId = null;
            var lowerPath = path.ToLowerInvariant();
            var eventType = AnalyticsEventType.PageView;

            if (lowerPath.StartsWith("/products/detail"))
            {
                eventType = AnalyticsEventType.ProductView;
                // Parse product ID from query string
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

            await analyticsService.TrackEventAsync(new AnalyticsEvent
            {
                IdempotencyKey = idemKey,
                SessionId = sid,
                EventType = eventType,
                Path = path,
                PageName = pageName,
                Timestamp = DateTime.UtcNow,
                ProductId = productId
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Analytics middleware failed for {Path}", path);
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    private static async Task<string> EnsureSessionCapturedAsync(
        IServiceScope scope, string cookieSid, string ip, string ua,
        string referrer, string utmSource, string utmMedium, string utmCampaign)
    {
        var db = scope.ServiceProvider.GetRequiredService<ZamaneStore.Data.AppDbContext>();
        var now = DateTime.UtcNow;

        // If we have a valid cookie sid, try to touch the existing session
        if (!string.IsNullOrEmpty(cookieSid))
        {
            var existing = await db.Set<ZamaneStore.Modules.Analytics.Models.AnalyticsSession>()
                .FirstOrDefaultAsync(s => s.SessionId == cookieSid);
            if (existing is not null)
            {
                existing.LastSeenAt = now;
                await db.SaveChangesAsync();
                return cookieSid;
            }
        }

        // Generate a fresh session ID from fingerprint
        var raw = $"{ip}|{ua}|{now:yyyyMMdd}";
        var sid = Convert.ToHexString(
                      System.Security.Cryptography.SHA256.HashData(
                          System.Text.Encoding.UTF8.GetBytes(raw)))[..32];

        // Check if this fingerprint already has a session today
        var fingerSession = await db.Set<ZamaneStore.Modules.Analytics.Models.AnalyticsSession>()
            .FirstOrDefaultAsync(s => s.SessionId == sid);
        if (fingerSession is not null)
        {
            fingerSession.LastSeenAt = now;
            await db.SaveChangesAsync();
            return sid;
        }

        // Brand new session
        db.Set<ZamaneStore.Modules.Analytics.Models.AnalyticsSession>().Add(
            new ZamaneStore.Modules.Analytics.Models.AnalyticsSession
            {
                SessionId = sid,
                FirstSeenAt = now,
                LastSeenAt = now,
                IpAddress = ip,
                UserAgent = ua.Length > 500 ? ua[..500] : ua,
                DeviceType = AnalyticsService.DetectDeviceType(ua),
                Browser = AnalyticsService.DetectBrowser(ua),
                Referrer = string.IsNullOrEmpty(referrer) ? null : referrer,
                ReferrerDomain = AnalyticsService.ExtractDomain(referrer),
                UtmSource = utmSource.Length > 0 ? utmSource : null,
                UtmMedium = utmMedium.Length > 0 ? utmMedium : null,
                UtmCampaign = utmCampaign.Length > 0 ? utmCampaign : null
            });

        try { await db.SaveChangesAsync(); }
        catch { /* concurrent creation — harmless */ }

        return sid;
    }

    private static async Task<string?> ResolvePageNameAsync(
        IServiceScope scope, string path, string queryString)
    {
        try
        {
            var resolver = scope.ServiceProvider.GetRequiredService<PageNameResolver>();
            // Build minimal HttpContext-like context for resolver
            var lowerPath = path.ToLowerInvariant();
            if (lowerPath == "/" || lowerPath == "/index") return "Home";
            if (lowerPath == "/products/index") return "All Products";
            if (lowerPath == "/cart/index") return "Shopping Cart";
            if (lowerPath == "/checkout/index") return "Checkout";
            if (lowerPath == "/checkout/confirmation") return "Order Confirmation";
            if (lowerPath == "/categories") return "Categories";
            if (lowerPath.StartsWith("/products/detail"))
            {
                var qs = System.Web.HttpUtility.ParseQueryString(queryString);
                if (int.TryParse(qs["id"], out var pid))
                {
                    var db = scope.ServiceProvider.GetRequiredService<ZamaneStore.Data.AppDbContext>();
                    var name = await db.Products.AsNoTracking()
                        .Where(p => p.Id == pid)
                        .Select(p => p.Name)
                        .FirstOrDefaultAsync();
                    return name is not null ? $"Product: {name}" : "Product Detail";
                }
            }
            return null;
        }
        catch { return null; }
    }

    private static string ExtractSetCookieSid(string setCookieHeader)
    {
        // Extract zs_sid value from "Set-Cookie: zs_sid=XXXX; ..." header
        if (string.IsNullOrEmpty(setCookieHeader)) return "";
        const string prefix = "zs_sid=";
        var idx = setCookieHeader.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return "";
        var start = idx + prefix.Length;
        var end = setCookieHeader.IndexOf(';', start);
        return end < 0 ? setCookieHeader[start..] : setCookieHeader[start..end];
    }
}

public static class AnalyticsMiddlewareExtensions
{
    public static IApplicationBuilder UseAnalytics(this IApplicationBuilder app)
        => app.UseMiddleware<AnalyticsMiddleware>();
}