using ZamaneStore.Data;
using ZamaneStore.Modules.Analytics.Models;

namespace ZamaneStore.Modules.Analytics.Middleware;

/// <summary>
/// Fire-and-forget async middleware.
/// The request pipeline is NEVER blocked — logging runs on a background thread.
/// </summary>
public class AnalyticsMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AnalyticsMiddleware> _logger;

    // Static paths to ignore (assets, health checks, admin)
    private static readonly HashSet<string> _ignorePrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "/css", "/js", "/lib", "/favicon", "/_blazor", "/uploads", "/admin"
    };

    public AnalyticsMiddleware(RequestDelegate next, ILogger<AnalyticsMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IServiceScopeFactory scopeFactory)
    {
        // Pass control to the next middleware IMMEDIATELY — do not await logging
        var logTask = LogAsync(context, scopeFactory);

        await _next(context);

        // Suppress unobserved task exceptions — logging failure must never crash the app
        _ = logTask.ContinueWith(
            t => _logger.LogWarning(t.Exception, "Analytics log failed"),
            TaskContinuationOptions.OnlyOnFaulted);
    }

    private static async Task LogAsync(HttpContext context, IServiceScopeFactory scopeFactory)
    {
        var path = context.Request.Path.Value ?? "/";

        // Skip static files and ignored prefixes
        if (_ignorePrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            return;

        // Resolve session — use existing cookie or create fingerprint
        var sessionId = context.Request.Cookies["zs_sid"]
                     ?? $"{context.Connection.RemoteIpAddress}-{context.Request.Headers["User-Agent"]}".GetHashCode().ToString("X");

        var ip = context.Connection.RemoteIpAddress?.ToString();

        // Determine funnel event type from path
        var eventType = path.ToLower() switch
        {
            var p when p.Contains("/cart") => "AddToCart",
            var p when p.Contains("/checkout") => "Checkout",
            _ => "PageView"
        };

        // Use a dedicated scope — DbContext is scoped, middleware is singleton
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        db.AnalyticsLogs.Add(new AnalyticsLog
        {
            Path = path,
            Timestamp = DateTime.UtcNow,
            IpAddress = ip,
            SessionId = sessionId,
            EventType = eventType
        });

        await db.SaveChangesAsync();
    }
}

// Extension method for clean registration in Program.cs
public static class AnalyticsMiddlewareExtensions
{
    public static IApplicationBuilder UseAnalytics(this IApplicationBuilder app)
        => app.UseMiddleware<AnalyticsMiddleware>();
}