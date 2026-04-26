using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Admin;

[Authorize]
public class DashboardModel : PageModel
{
    private readonly AppDbContext _db;
    public DashboardModel(AppDbContext db) => _db = db;

    // ── Date range ────────────────────────────────────────────────────────
    [BindProperty(SupportsGet = true)]
    public int Days { get; set; } = 30;

    // ── Financial KPIs ────────────────────────────────────────────────────
    public decimal GrossSales { get; private set; }
    public decimal NetSales { get; private set; }
    public decimal ShippingRevenue { get; private set; }
    public decimal AverageOrderValue { get; private set; }
    public int TotalOrders { get; private set; }
    public int PendingOrders { get; private set; }

    // ── Traffic KPIs ──────────────────────────────────────────────────────
    public int TotalSessions { get; private set; }
    public int UniqueVisitors { get; private set; }
    public int TotalPageViews { get; private set; }

    // ── Funnel ────────────────────────────────────────────────────────────
    public int FunnelSessions { get; private set; }
    public int FunnelAddToCart { get; private set; }
    public int FunnelCheckoutStarted { get; private set; }
    public int FunnelCheckoutCompleted { get; private set; }
    public double RateAtcFromSessions { get; private set; }
    public double RateCheckoutFromAtc { get; private set; }
    public double RateCompletedFromCheckout { get; private set; }

    // ── Device breakdown ──────────────────────────────────────────────────
    public int MobileVisitors { get; private set; }
    public int DesktopVisitors { get; private set; }
    public int TabletVisitors { get; private set; }

    // ── Geo ───────────────────────────────────────────────────────────────
    public List<GeoRow> TopCountries { get; private set; } = new();
    public List<GeoRow> TopCities { get; private set; } = new();

    // ── Top pages ─────────────────────────────────────────────────────────
    public List<(string PageName, int Views)> TopPages { get; private set; } = new();

    // ── Top referrers ─────────────────────────────────────────────────────
    public List<(string Domain, int Sessions)> TopReferrers { get; private set; } = new();

    // ── Daily trend ───────────────────────────────────────────────────────
    public List<(string Date, int Sessions, decimal Revenue)> DailyTrend
    { get; private set; } = new();

    // ── Product analytics ─────────────────────────────────────────────────
    public List<ProductAnalyticsRow> TopProducts { get; private set; } = new();

    // ── Recent orders ─────────────────────────────────────────────────────
    public List<Order> RecentOrders { get; private set; } = new();

    // ─────────────────────────────────────────────────────────────────────
    public async Task OnGetAsync()
    {
        var since = DateTime.UtcNow.Date.AddDays(-Days);

        await LoadFinancialKpisAsync(since);
        await LoadTrafficAndFunnelAsync(since);
        await LoadGeoAsync(since);
        await LoadTopPagesAsync(since);
        await LoadTopReferrersAsync(since);
        await LoadDailyTrendAsync(since);
        await LoadProductAnalyticsAsync(since);
        await LoadRecentOrdersAsync();
    }

    private async Task LoadFinancialKpisAsync(DateTime since)
    {
        var orders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= since && o.Status != OrderStatus.Cancelled)
            .Select(o => new { o.SubTotal, o.ShippingCost, o.TotalAmount, o.Status })
            .ToListAsync();

        var allOrders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= since)
            .Select(o => new { o.Status })
            .ToListAsync();

        TotalOrders = allOrders.Count(o => o.Status != OrderStatus.Cancelled);
        PendingOrders = allOrders.Count(o => o.Status == OrderStatus.Pending);
        GrossSales = orders.Sum(o => o.SubTotal);
        ShippingRevenue = orders.Sum(o => o.ShippingCost);
        NetSales = GrossSales;
        AverageOrderValue = TotalOrders > 0 ? GrossSales / TotalOrders : 0;
    }

    private async Task LoadTrafficAndFunnelAsync(DateTime since)
    {
        var events = await _db.Set<AnalyticsEvent>()
            .AsNoTracking()
            .Where(e => e.Timestamp >= since)
            .Select(e => new { e.SessionId, e.EventType })
            .ToListAsync();

        var sessions = await _db.Set<AnalyticsSession>()
            .AsNoTracking()
            .Where(s => s.FirstSeenAt >= since)
            .Select(s => new { s.SessionId, s.DeviceType })
            .ToListAsync();

        TotalSessions = sessions.Count;
        UniqueVisitors = sessions.Select(s => s.SessionId).Distinct().Count();

        TotalPageViews = events.Count(e =>
            e.EventType == AnalyticsEventType.PageView ||
            e.EventType == AnalyticsEventType.ProductView ||
            e.EventType == AnalyticsEventType.CartViewed ||
            e.EventType == AnalyticsEventType.CheckoutStarted);

        FunnelSessions = TotalSessions;
        FunnelAddToCart = events.Where(e => e.EventType == AnalyticsEventType.AddToCart).Select(e => e.SessionId).Distinct().Count();
        FunnelCheckoutStarted = events.Where(e => e.EventType == AnalyticsEventType.CheckoutStarted).Select(e => e.SessionId).Distinct().Count();
        FunnelCheckoutCompleted = events.Where(e => e.EventType == AnalyticsEventType.CheckoutCompleted).Select(e => e.SessionId).Distinct().Count();

        RateAtcFromSessions = Pct(FunnelAddToCart, FunnelSessions);
        RateCheckoutFromAtc = Pct(FunnelCheckoutStarted, FunnelAddToCart);
        RateCompletedFromCheckout = Pct(FunnelCheckoutCompleted, FunnelCheckoutStarted);

        MobileVisitors = sessions.Count(s => s.DeviceType == "Mobile");
        DesktopVisitors = sessions.Count(s => s.DeviceType == "Desktop");
        TabletVisitors = sessions.Count(s => s.DeviceType == "Tablet");
    }

    private async Task LoadGeoAsync(DateTime since)
    {
        var geoSessions = await _db.Set<AnalyticsSession>()
            .AsNoTracking()
            .Where(s => s.FirstSeenAt >= since)
            .Select(s => new { s.Country, s.City })
            .ToListAsync();

        var withCountry = geoSessions.Where(s => !string.IsNullOrEmpty(s.Country)).ToList();
        var totalGeo = withCountry.Count;

        TopCountries = withCountry
            .GroupBy(s => s.Country!)
            .Select(g => new GeoRow
            {
                Name = g.Key == "Local" ? "🖥 Local / Dev" : g.Key,
                Sessions = g.Count(),
                Pct = totalGeo > 0 ? Math.Round((double)g.Count() / totalGeo * 100, 1) : 0
            })
            .OrderByDescending(r => r.Sessions)
            .Take(10)
            .ToList();

        var withCity = geoSessions.Where(s => !string.IsNullOrEmpty(s.City)).ToList();
        var totalCity = withCity.Count;

        TopCities = withCity
            .GroupBy(s => new { s.City, s.Country })
            .Select(g => new GeoRow
            {
                Name = g.Key.City == "Local" ? "🖥 Local / Dev" : g.Key.City!,
                Country = g.Key.Country == "Local" ? null : g.Key.Country,
                Sessions = g.Count(),
                Pct = totalCity > 0 ? Math.Round((double)g.Count() / totalCity * 100, 1) : 0
            })
            .OrderByDescending(r => r.Sessions)
            .Take(10)
            .ToList();
    }

    private async Task LoadTopPagesAsync(DateTime since)
    {
        var pageEvents = await _db.Set<AnalyticsEvent>()
            .AsNoTracking()
            .Where(e => e.Timestamp >= since &&
                       (e.EventType == AnalyticsEventType.PageView ||
                        e.EventType == AnalyticsEventType.ProductView ||
                        e.EventType == AnalyticsEventType.CartViewed ||
                        e.EventType == AnalyticsEventType.CheckoutStarted))
            .Select(e => new { e.PageName, e.Path })
            .ToListAsync();

        TopPages = pageEvents
            .GroupBy(e => e.PageName ?? e.Path)
            .Select(g => (g.Key ?? "Unknown", g.Count()))
            .OrderByDescending(x => x.Item2)
            .Take(10)
            .ToList();
    }

    private async Task LoadTopReferrersAsync(DateTime since)
    {
        var sessionRefs = await _db.Set<AnalyticsSession>()
            .AsNoTracking()
            .Where(s => s.FirstSeenAt >= since && s.ReferrerDomain != null)
            .Select(s => s.ReferrerDomain!)
            .ToListAsync();

        TopReferrers = sessionRefs
            .GroupBy(r => r)
            .Select(g => (g.Key, g.Count()))
            .OrderByDescending(x => x.Item2)
            .Take(8)
            .ToList();
    }

    private async Task LoadDailyTrendAsync(DateTime since)
    {
        var sinceStr = since.ToString("yyyy-MM-dd");

        var snapshots = await _db.Set<AnalyticsDailySnapshot>()
            .AsNoTracking()
            .Where(s => string.Compare(s.SnapshotDate, sinceStr) >= 0)
            .OrderBy(s => s.SnapshotDate)
            .Select(s => new { s.SnapshotDate, s.TotalSessions, s.GrossSales })
            .ToListAsync();

        DailyTrend = snapshots
            .Select(s => (s.SnapshotDate, s.TotalSessions, s.GrossSales))
            .ToList();
    }

    private async Task LoadProductAnalyticsAsync(DateTime since)
    {
        var sinceStr = since.ToString("yyyy-MM-dd");

        var stats = await _db.Set<AnalyticsProductStats>()
            .AsNoTracking()
            .Where(s => string.Compare(s.SnapshotDate, sinceStr) >= 0)
            .ToListAsync();

        if (stats.Any())
        {
            TopProducts = stats
                .GroupBy(s => new { s.ProductId, s.ProductName })
                .Select(g => new ProductAnalyticsRow
                {
                    ProductId = g.Key.ProductId,
                    ProductName = g.Key.ProductName,
                    TotalViews = g.Sum(s => s.Views),
                    AddToCartCount = g.Sum(s => s.AddToCartCount),
                    UnitsSold = g.Sum(s => s.UnitsSold),
                    Revenue = g.Sum(s => s.Revenue),
                    SellThroughRate = g.OrderByDescending(s => s.SnapshotDate)
                                        .Select(s => s.SellThroughRate)
                                        .FirstOrDefault()
                })
                .OrderByDescending(r => r.Revenue)
                .Take(10)
                .ToList();
        }
        else
        {
            // FIX: تم سحب البيانات للذاكرة أولاً قبل إجراء الـ GroupBy والـ Sum
            // لتجنب خطأ الـ SQLite مع الـ Decimal
            var rawOrderItems = await _db.OrderItems
                .AsNoTracking()
                .Where(oi => oi.Order.CreatedAt >= since && oi.Order.Status != OrderStatus.Cancelled)
                .Select(oi => new {
                    oi.ProductId,
                    ProductName = oi.Product.Name,
                    oi.Quantity,
                    oi.UnitPrice
                })
                .ToListAsync();

            var soldItems = rawOrderItems
                .GroupBy(oi => new { oi.ProductId, oi.ProductName })
                .Select(g => new
                {
                    g.Key.ProductId,
                    g.Key.ProductName,
                    UnitsSold = g.Sum(oi => oi.Quantity),
                    Revenue = g.Sum(oi => oi.UnitPrice * oi.Quantity)
                })
                .OrderByDescending(g => g.Revenue)
                .Take(10)
                .ToList();

            TopProducts = soldItems.Select(s => new ProductAnalyticsRow
            {
                ProductId = s.ProductId,
                ProductName = s.ProductName,
                TotalViews = 0,
                AddToCartCount = 0,
                UnitsSold = s.UnitsSold,
                Revenue = s.Revenue,
                SellThroughRate = 0
            }).ToList();
        }
    }

    private async Task LoadRecentOrdersAsync()
    {
        RecentOrders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .OrderByDescending(o => o.CreatedAt)
            .Take(10)
            .ToListAsync();
    }

    private static double Pct(int numerator, int denominator)
        => denominator > 0 ? Math.Round((double)numerator / denominator * 100, 1) : 0;
}

public class ProductAnalyticsRow
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int TotalViews { get; set; }
    public int AddToCartCount { get; set; }
    public int UnitsSold { get; set; }
    public decimal Revenue { get; set; }
    public decimal SellThroughRate { get; set; }
    public string SellThroughPct => $"{SellThroughRate * 100:F0}%";
}

public class GeoRow
{
    public string Name { get; set; } = string.Empty;
    public string? Country { get; set; }   // only used for cities
    public int Sessions { get; set; }
    public double Pct { get; set; }
}