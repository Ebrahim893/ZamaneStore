using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Modules.Analytics.Services;

/// <summary>
/// Background service that runs every hour to pre-aggregate analytics data
/// into AnalyticsDailySnapshots and AnalyticsProductStats.
///
/// BUG FIX: Previously registered as AddScoped (never ran). Now registered
/// via AddHostedService in ServiceCollectionExtensions so it actually starts.
///
/// BUG FIX: Cancelled orders are now excluded from GrossSales, ShippingRevenue,
/// NetSales, AverageOrderValue, and CompletedOrders counts in snapshots.
/// </summary>
public class AnalyticsAggregationService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AnalyticsAggregationService> _logger;
    private readonly TimeSpan _interval = TimeSpan.FromHours(1);

    public AnalyticsAggregationService(
        IServiceScopeFactory scopeFactory,
        ILogger<AnalyticsAggregationService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AnalyticsAggregationService started");

        // Run immediately on startup to populate today's snapshot
        await AggregateAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(_interval, stoppingToken);
            await AggregateAsync(stoppingToken);
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    private async Task AggregateAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Aggregate the last 2 days (today + yesterday) to catch late events
            var dates = new[] { DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddDays(-1) };

            foreach (var date in dates)
            {
                await AggregateForDateAsync(db, date, ct);
                await AggregateProductStatsForDateAsync(db, date, ct);
            }

            _logger.LogInformation("Analytics aggregation completed for {Dates}",
                string.Join(", ", dates.Select(d => d.ToString("yyyy-MM-dd"))));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "Analytics aggregation failed");
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    private static async Task AggregateForDateAsync(
        AppDbContext db, DateTime date, CancellationToken ct)
    {
        var dateStr = date.ToString("yyyy-MM-dd");
        var dayStart = date;
        var dayEnd = date.AddDays(1);

        // ── Pull raw events for the day ────────────────────────────────────
        var events = await db.Set<AnalyticsEvent>()
            .AsNoTracking()
            .Where(e => e.Timestamp >= dayStart && e.Timestamp < dayEnd)
            .Select(e => new { e.SessionId, e.EventType, e.OrderId, e.OrderValue })
            .ToListAsync(ct);

        // ── Pull session data for the day ──────────────────────────────────
        var sessions = await db.Set<AnalyticsSession>()
            .AsNoTracking()
            .Where(s => s.FirstSeenAt >= dayStart && s.FirstSeenAt < dayEnd)
            .Select(s => new { s.SessionId, s.DeviceType })
            .ToListAsync(ct);

        // ── BUG FIX: Exclude Cancelled orders from sales figures ───────────
        // Previously all orders were included, making Gross Sales and related
        // KPIs count revenue from cancelled orders that were never fulfilled.
        var orders = await db.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= dayStart &&
                        o.CreatedAt < dayEnd &&
                        o.Status != OrderStatus.Cancelled)
            .Select(o => new { o.SubTotal, o.ShippingCost, o.TotalAmount })
            .ToListAsync(ct);

        // ── Calculate metrics in memory ────────────────────────────────────
        var atcSessions = events.Where(e => e.EventType == AnalyticsEventType.AddToCart)
                                      .Select(e => e.SessionId).Distinct().Count();
        var checkoutSessions = events.Where(e => e.EventType == AnalyticsEventType.CheckoutStarted)
                                      .Select(e => e.SessionId).Distinct().Count();
        var completedOrders = orders.Count;
        var grossSales = orders.Sum(o => o.SubTotal);
        var shippingRevenue = orders.Sum(o => o.ShippingCost);

        var snapshot = new AnalyticsDailySnapshot
        {
            SnapshotDate = dateStr,
            TotalSessions = sessions.Count,
            UniqueVisitors = sessions.Select(s => s.SessionId).Distinct().Count(),
            TotalPageViews = events.Count(e => e.EventType is
                                    AnalyticsEventType.PageView or
                                    AnalyticsEventType.ProductView or
                                    AnalyticsEventType.CartViewed or
                                    AnalyticsEventType.CheckoutStarted),
            AddToCartSessions = atcSessions,
            CheckoutSessions = checkoutSessions,
            CompletedOrders = completedOrders,
            GrossSales = grossSales,
            ShippingRevenue = shippingRevenue,
            NetSales = grossSales,
            AverageOrderValue = completedOrders > 0 ? grossSales / completedOrders : 0,
            MobileVisitors = sessions.Count(s => s.DeviceType == "Mobile"),
            DesktopVisitors = sessions.Count(s => s.DeviceType == "Desktop"),
            TabletVisitors = sessions.Count(s => s.DeviceType == "Tablet"),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        // ── Upsert: insert or update existing snapshot ─────────────────────
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AnalyticsDailySnapshots"
                ("SnapshotDate","TotalSessions","UniqueVisitors","TotalPageViews",
                 "AddToCartSessions","CheckoutSessions","CompletedOrders",
                 "GrossSales","ShippingRevenue","NetSales","AverageOrderValue",
                 "MobileVisitors","DesktopVisitors","TabletVisitors","CreatedAt","UpdatedAt")
            VALUES ({0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15})
            ON CONFLICT("SnapshotDate") DO UPDATE SET
                "TotalSessions"     = excluded."TotalSessions",
                "UniqueVisitors"    = excluded."UniqueVisitors",
                "TotalPageViews"    = excluded."TotalPageViews",
                "AddToCartSessions" = excluded."AddToCartSessions",
                "CheckoutSessions"  = excluded."CheckoutSessions",
                "CompletedOrders"   = excluded."CompletedOrders",
                "GrossSales"        = excluded."GrossSales",
                "ShippingRevenue"   = excluded."ShippingRevenue",
                "NetSales"          = excluded."NetSales",
                "AverageOrderValue" = excluded."AverageOrderValue",
                "MobileVisitors"    = excluded."MobileVisitors",
                "DesktopVisitors"   = excluded."DesktopVisitors",
                "TabletVisitors"    = excluded."TabletVisitors",
                "UpdatedAt"         = excluded."UpdatedAt"
            """,
            snapshot.SnapshotDate, snapshot.TotalSessions, snapshot.UniqueVisitors,
            snapshot.TotalPageViews, snapshot.AddToCartSessions, snapshot.CheckoutSessions,
            snapshot.CompletedOrders, snapshot.GrossSales, snapshot.ShippingRevenue,
            snapshot.NetSales, snapshot.AverageOrderValue, snapshot.MobileVisitors,
            snapshot.DesktopVisitors, snapshot.TabletVisitors,
            snapshot.CreatedAt.ToString("o"), snapshot.UpdatedAt.ToString("o"));
    }

    // ─────────────────────────────────────────────────────────────────────
    private static async Task AggregateProductStatsForDateAsync(
        AppDbContext db, DateTime date, CancellationToken ct)
    {
        var dateStr = date.ToString("yyyy-MM-dd");
        var dayStart = date;
        var dayEnd = date.AddDays(1);

        // Product views
        var productViews = await db.Set<AnalyticsEvent>()
            .AsNoTracking()
            .Where(e => e.Timestamp >= dayStart && e.Timestamp < dayEnd &&
                        e.EventType == AnalyticsEventType.ProductView &&
                        e.ProductId != null)
            .GroupBy(e => new { e.ProductId, e.ProductName })
            .Select(g => new { g.Key.ProductId, g.Key.ProductName, Views = g.Count() })
            .ToListAsync(ct);

        // AddToCart events
        var atcEvents = await db.Set<AnalyticsEvent>()
            .AsNoTracking()
            .Where(e => e.Timestamp >= dayStart && e.Timestamp < dayEnd &&
                        e.EventType == AnalyticsEventType.AddToCart &&
                        e.ProductId != null)
            .GroupBy(e => e.ProductId)
            .Select(g => new { ProductId = g.Key, Count = g.Count(), Units = g.Sum(e => e.Quantity ?? 1) })
            .ToListAsync(ct);

        // BUG FIX: Exclude cancelled orders from units sold / revenue
        var soldItems = await db.OrderItems
            .AsNoTracking()
            .Where(oi => oi.Order.CreatedAt >= dayStart &&
                         oi.Order.CreatedAt < dayEnd &&
                         oi.Order.Status != OrderStatus.Cancelled)
            .GroupBy(oi => new { oi.ProductId, oi.Product.Name })
            .Select(g => new
            {
                g.Key.ProductId,
                g.Key.Name,
                UnitsSold = g.Sum(oi => oi.Quantity),
                Revenue = g.Sum(oi => oi.UnitPrice * oi.Quantity)
            })
            .ToListAsync(ct);

        // Current stock for sell-through calculation
        var productIds = productViews.Select(p => p.ProductId!.Value)
                           .Union(soldItems.Select(s => s.ProductId))
                           .Distinct().ToList();

        var stockLevels = await db.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.StockQuantity })
            .ToListAsync(ct);

        // ── Build and upsert per-product rows ──────────────────────────────
        var allProductIds = productViews.Select(p => p.ProductId!.Value)
            .Union(soldItems.Select(s => s.ProductId))
            .Distinct();

        foreach (var pid in allProductIds)
        {
            var viewData = productViews.FirstOrDefault(p => p.ProductId == pid);
            var atcData = atcEvents.FirstOrDefault(a => a.ProductId == pid);
            var saleData = soldItems.FirstOrDefault(s => s.ProductId == pid);
            var stockData = stockLevels.FirstOrDefault(s => s.Id == pid);

            var productName = saleData?.Name ?? viewData?.ProductName ?? stockData?.Name ?? "Unknown";
            var unitsSold = saleData?.UnitsSold ?? 0;
            var stock = stockData?.StockQuantity ?? 0;
            var sellThrough = (unitsSold + stock) > 0
                ? (decimal)unitsSold / (unitsSold + stock)
                : 0m;

            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "AnalyticsProductStats"
                    ("SnapshotDate","ProductId","ProductName","Views","AddToCartCount",
                     "UnitsSold","Revenue","StockAtSnapshot","SellThroughRate")
                VALUES ({0},{1},{2},{3},{4},{5},{6},{7},{8})
                ON CONFLICT("SnapshotDate","ProductId") DO UPDATE SET
                    "Views"          = excluded."Views",
                    "AddToCartCount" = excluded."AddToCartCount",
                    "UnitsSold"      = excluded."UnitsSold",
                    "Revenue"        = excluded."Revenue",
                    "StockAtSnapshot"= excluded."StockAtSnapshot",
                    "SellThroughRate"= excluded."SellThroughRate"
                """,
                dateStr, pid, productName,
                viewData?.Views ?? 0,
                atcData?.Count ?? 0,
                unitsSold,
                saleData?.Revenue ?? 0m,
                stock,
                sellThrough);
        }
    }
}