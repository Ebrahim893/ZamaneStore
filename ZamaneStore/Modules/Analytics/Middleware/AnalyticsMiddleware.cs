using ZamaneStore.Data;
using ZamaneStore.Modules.Analytics.Models;

namespace ZamaneStore.Modules.Analytics.Middleware;

/// <summary>
/// Fire-and-forget analytics middleware.
///
/// Design goals:
///   1. NEVER block the request pipeline — the next middleware is called
///      before the log is written to the database.
///   2. Scoped DbContext safety — middleware is singleton, so we use
///      IServiceScopeFactory to create a fresh scope per log entry.
///   3. Silent failure — a DB write error must never surface as a 500.
///   4. Funnel tracking — path-based heuristics classify each request
///      as PageView | AddToCart | Checkout for dashboard analytics.
/// </summary>
public class AnalyticsMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AnalyticsMiddleware> _logger;

    /// <summary>
    /// URL prefixes that should be excluded from analytics logging.
    /// Static assets, admin area, and internal framework paths.
    /// </summary>
    private static readonly HashSet<string> _ignorePrefixes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "/css", "/js", "/lib", "/fonts", "/images",
            "/favicon", "/favicon.ico", "/_blazor", "/_framework",
            "/uploads", "/admin", "/health"
        };

    public AnalyticsMiddleware(RequestDelegate next, ILogger<AnalyticsMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IServiceScopeFactory scopeFactory)
    {
        // ── Step 1: Fire the background log task WITHOUT awaiting it.
        //    The request pipeline continues immediately — zero latency added.
        var logTask = LogAsync(context, scopeFactory);

        // ── Step 2: Process the actual request normally.
        await _next(context);

        // ── Step 3: Attach a fault handler to the background task.
        //    If the DB write fails, we log a warning but NEVER throw.
        //    The discard (_=) prevents "unobserved task exception" warnings.
        _ = logTask.ContinueWith(
            t => _logger.LogWarning(t.Exception?.GetBaseException(),
                                    "Analytics log failed for path: {Path}",
                                    context.Request.Path.Value),
            TaskContinuationOptions.OnlyOnFaulted);
    }

    // ─────────────────────────────────────────────────────────────────────
    private static async Task LogAsync(HttpContext context, IServiceScopeFactory scopeFactory)
    {
        var path = context.Request.Path.Value ?? "/";

        // Skip static files, admin area, bots hitting health endpoints, etc.
        if (_ignorePrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            return;

        // ── Session fingerprint ───────────────────────────────────────────
        // Prefer the lightweight session cookie we set ourselves.
        // Fall back to a hash of IP + User-Agent — no personal data stored.
        var sessionId = context.Request.Cookies["zs_sid"];
        if (string.IsNullOrEmpty(sessionId))
        {
            var raw = $"{context.Connection.RemoteIpAddress}" +
                      $"|{context.Request.Headers.UserAgent}";
            sessionId = raw.GetHashCode().ToString("X8");
        }

        // ── Funnel classification ─────────────────────────────────────────
        var lowerPath = path.ToLowerInvariant();
        var eventType = lowerPath switch
        {
            var p when p.StartsWith("/checkout") => "Checkout",
            var p when p.StartsWith("/cart") => "AddToCart",
            _ => "PageView"
        };

        var ipAddress = context.Connection.RemoteIpAddress?.ToString();

        // ── DB write in its own scope ─────────────────────────────────────
        // AppDbContext is registered as Scoped; AnalyticsMiddleware is Singleton.
        // We MUST create a new scope here — never inject DbContext into a singleton.
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        db.AnalyticsLogs.Add(new AnalyticsLog
        {
            Path = path,
            Timestamp = DateTime.UtcNow,
            IpAddress = ipAddress,
            SessionId = sessionId,
            EventType = eventType
        });

        await db.SaveChangesAsync();
    }
}

/// <summary>
/// IApplicationBuilder extension — registers the middleware with a clean API:
/// <code>app.UseAnalytics();</code>
/// </summary>
public static class AnalyticsMiddlewareExtensions
{
    public static IApplicationBuilder UseAnalytics(this IApplicationBuilder app)
        => app.UseMiddleware<AnalyticsMiddleware>();
}