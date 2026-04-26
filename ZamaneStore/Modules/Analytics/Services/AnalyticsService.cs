using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Analytics.Models;

namespace ZamaneStore.Modules.Analytics.Services;

// ═════════════════════════════════════════════════════════════════════════════
// INTERFACE
// ═════════════════════════════════════════════════════════════════════════════

public interface IAnalyticsService
{
    /// <summary>
    /// Resolves or creates a session record for this visitor.
    /// Returns the stable SessionId string (not the DB PK).
    /// </summary>
    Task<string> EnsureSessionAsync(HttpContext context);

    /// <summary>
    /// Records an idempotent event. If IdempotencyKey already exists in DB,
    /// the insert is silently skipped — no exception, no duplicate row.
    /// </summary>
    Task TrackEventAsync(AnalyticsEvent evt);

    /// <summary>
    /// Convenience: track a PageView or ProductView without the caller
    /// having to construct the full event object.
    /// </summary>
    Task TrackPageViewAsync(string sessionId, string path, string? pageName,
                            int? productId = null, string? productName = null);
}

// ═════════════════════════════════════════════════════════════════════════════
// IMPLEMENTATION
// ═════════════════════════════════════════════════════════════════════════════

public class AnalyticsService : IAnalyticsService
{
    private readonly AppDbContext _db;
    private readonly ILogger<AnalyticsService> _logger;

    public AnalyticsService(AppDbContext db, ILogger<AnalyticsService> logger)
    {
        _db = db;
        _logger = logger;
    }

    // ─────────────────────────────────────────────────────────────────────
    public async Task<string> EnsureSessionAsync(HttpContext context)
    {
        var sessionId = ResolveSessionId(context);
        var now = DateTime.UtcNow;

        // Try to find existing session
        var existing = await _db.Set<AnalyticsSession>()
            .FirstOrDefaultAsync(s => s.SessionId == sessionId);

        if (existing is not null)
        {
            // Touch the LastSeenAt — keeps session "alive"
            existing.LastSeenAt = now;
            await _db.SaveChangesAsync();
            return sessionId;
        }

        // New session — parse UA + referrer
        var ua = context.Request.Headers.UserAgent.ToString();
        var referrer = context.Request.Headers.Referer.ToString();

        var session = new AnalyticsSession
        {
            SessionId = sessionId,
            FirstSeenAt = now,
            LastSeenAt = now,
            IpAddress = context.Connection.RemoteIpAddress?.ToString(),
            UserAgent = ua.Length > 500 ? ua[..500] : ua,
            DeviceType = DetectDeviceType(ua),
            Browser = DetectBrowser(ua),
            Referrer = string.IsNullOrEmpty(referrer) ? null : referrer,
            ReferrerDomain = ExtractDomain(referrer),
            UtmSource = context.Request.Query["utm_source"],
            UtmMedium = context.Request.Query["utm_medium"],
            UtmCampaign = context.Request.Query["utm_campaign"]
        };

        _db.Set<AnalyticsSession>().Add(session);

        try { await _db.SaveChangesAsync(); }
        catch (Exception ex)
        {
            // Race condition: another request created this session concurrently — harmless
            _logger.LogDebug(ex, "Session {Id} already created by concurrent request", sessionId);
        }

        return sessionId;
    }

    // ─────────────────────────────────────────────────────────────────────
    public async Task TrackEventAsync(AnalyticsEvent evt)
    {
        try
        {
            // ── FIX: Ensure the session row exists BEFORE inserting the event ──
            // AddToCart and other POST-based events are NOT tracked by the middleware
            // (which only handles GET requests). This means when a user clicks
            // "Add to Cart", the session may not exist in the DB yet — which causes
            // the FOREIGN KEY constraint error on AnalyticsEvents.SessionId.
            // Solution: upsert the session using raw SQL (INSERT OR IGNORE) so it's
            // guaranteed to exist before the event insert runs.
            var now = DateTime.UtcNow;
            await _db.Database.ExecuteSqlRawAsync("""
                INSERT OR IGNORE INTO "AnalyticsSessions"
                    ("SessionId","FirstSeenAt","LastSeenAt","IpAddress","UserAgent",
                     "DeviceType","Browser","Country","City","Referrer","ReferrerDomain",
                     "UtmSource","UtmMedium","UtmCampaign")
                VALUES ({0},{1},{2},'','','Desktop','Unknown',NULL,NULL,NULL,NULL,NULL,NULL,NULL)
                """,
                evt.SessionId,
                now.ToString("o"),
                now.ToString("o")
            );

            // ── Check idempotency ─────────────────────────────────────────────
            var exists = await _db.AnalyticsEvents
                .AnyAsync(e => e.IdempotencyKey == evt.IdempotencyKey);

            if (exists)
            {
                _logger.LogInformation("Event with key {Key} already exists, skipping.", evt.IdempotencyKey);
                return;
            }

            // ── Insert the event ──────────────────────────────────────────────
            await _db.AnalyticsEvents.AddAsync(evt);
            await _db.SaveChangesAsync();

            _logger.LogInformation("Event {Type} tracked successfully.", evt.EventType);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "FAILED to track event {Type}. Error: {Message}", evt.EventType, ex.Message);
            // لا نقوم بـ throw عشان فشل الـ analytics لا يوقف العملية الأساسية (AddToCart مثلاً)
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    public Task TrackPageViewAsync(string sessionId, string path, string? pageName,
                                   int? productId = null, string? productName = null)
    {
        var eventType = productId.HasValue
            ? AnalyticsEventType.ProductView
            : AnalyticsEventType.PageView;

        return TrackEventAsync(new AnalyticsEvent
        {
            IdempotencyKey = Guid.NewGuid().ToString(),
            SessionId = sessionId,
            EventType = eventType,
            Path = path,
            PageName = pageName,
            Timestamp = DateTime.UtcNow,
            ProductId = productId,
            ProductName = productName
        });
    }

    // ─────────────────────────────────────────────────────────────────────
    // PRIVATE HELPERS
    // ─────────────────────────────────────────────────────────────────────

    internal static string ResolveSessionId(HttpContext context)
    {
        const string cookieName = "zs_sid";

        // Priority 1: existing persistent cookie (30-day session)
        var cookie = context.Request.Cookies[cookieName];
        if (!string.IsNullOrEmpty(cookie) && cookie.Length <= 100)
            return cookie;

        // Priority 2: generate stable fingerprint + set cookie
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var ua = context.Request.Headers.UserAgent.ToString();
        var raw = $"{ip}|{ua}|{DateTime.UtcNow:yyyyMMdd}"; // rotates daily
        var sid = Convert.ToHexString(
                      System.Security.Cryptography.SHA256.HashData(
                          System.Text.Encoding.UTF8.GetBytes(raw)))
                  [..32]; // 32-char hex

        // Set the cookie so future requests use the stable ID
        context.Response.Cookies.Append(cookieName, sid, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddDays(30),
            IsEssential = false   // not required for core functionality
        });

        return sid;
    }

    internal static string DetectDeviceType(string ua)
    {
        if (string.IsNullOrEmpty(ua)) return "Desktop";
        var u = ua.ToLowerInvariant();
        if (u.Contains("tablet") || u.Contains("ipad")) return "Tablet";
        if (u.Contains("mobile") || u.Contains("android") ||
            u.Contains("iphone") || u.Contains("windows phone")) return "Mobile";
        return "Desktop";
    }

    internal static string DetectBrowser(string ua)
    {
        if (string.IsNullOrEmpty(ua)) return "Unknown";
        var u = ua.ToLowerInvariant();
        if (u.Contains("edg/")) return "Edge";
        if (u.Contains("opr/")) return "Opera";
        if (u.Contains("chrome")) return "Chrome";
        if (u.Contains("firefox")) return "Firefox";
        if (u.Contains("safari")) return "Safari";
        return "Other";
    }

    internal static string? ExtractDomain(string? referrer)
    {
        if (string.IsNullOrEmpty(referrer)) return null;
        try
        {
            var uri = new Uri(referrer);
            return uri.Host.Replace("www.", "");
        }
        catch { return null; }
    }
}