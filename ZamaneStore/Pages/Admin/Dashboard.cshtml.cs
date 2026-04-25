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
    public int Days { get; set; } = 30;   // default: last 30 days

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

    // ── Funnel (session-based, zero double-counting) ──────────────────────
    public int FunnelSessions { get; private set; }  // all sessions
    public int FunnelAddToCart { get; private set; }  // sessions with ATC event
    public int FunnelCheckoutStarted { get; private set; }  // sessions reaching checkout
    public int FunnelCheckoutCompleted { get; private set; }  // sessions that placed order
    public double RateAtcFromSessions { get; private set; }  // ATC / Sessions
    public double RateCheckoutFromAtc { get; private set; }  // Checkout / ATC
    public double RateCompletedFromCheckout { get; private set; }// Completed / Checkout

    // ── Device breakdown ──────────────────────────────────────────────────
    public int MobileVisitors { get; private set; }
    public int DesktopVisitors { get; private set; }
    public int TabletVisitors { get; private set; }

    // ── Top pages ─────────────────────────────────────────────────────────
    public List<(string PageName, int Views)> TopPages { get; private set; } = new();

    // ── Top referrers ─────────────────────────────────────────────────────
    public List<(string Domain, int Sessions)> TopReferrers { get; private set; } = new();

    // ── Daily trend (for sparkline) ────────────────────────────────────────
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
        await LoadTopPagesAsync(since);
        await LoadTopReferrersAsync(since);
        await LoadDailyTrendAsync(since);
        await LoadProductAnalyticsAsync(since);
        await LoadRecentOrdersAsync();
    }

    // ─────────────────────────────────────────────────────────────────────
    // FINANCIAL KPIs — from Orders table (authoritative source)
    // ─────────────────────────────────────────────────────────────────────
    private async Task LoadFinancialKpisAsync(DateTime since)
    {
        var orders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= since)
            .Select(o => new { o.SubTotal, o.ShippingCost, o.TotalAmount, o.Status })
            .ToListAsync();

        TotalOrders = orders.Count;
        PendingOrders = orders.Count(o => o.Status == OrderStatus.Pending);
        GrossSales = orders.Sum(o => o.SubTotal);
        ShippingRevenue = orders.Sum(o => o.ShippingCost);
        NetSales = GrossSales;   // No refunds implemented yet
        AverageOrderValue = TotalOrders > 0 ? GrossSales / TotalOrders : 0;
    }

    // ─────────────────────────────────────────────────────────────────────
    // TRAFFIC + FUNNEL — from AnalyticsEvents (session-based)
    // ─────────────────────────────────────────────────────────────────────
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

        // Traffic
        TotalSessions = sessions.Count;
        UniqueVisitors = sessions.Select(s => s.SessionId).Distinct().Count();
        TotalPageViews = events.Count(e =>
            e.EventType == AnalyticsEventType.PageView || e.EventType == AnalyticsEventType.ProductView);

        // Funnel: count DISTINCT sessions at each step
        FunnelSessions = TotalSessions;
        FunnelAddToCart = events
            .Where(e => e.EventType == AnalyticsEventType.AddToCart)
            .Select(e => e.SessionId).Distinct().Count();
        FunnelCheckoutStarted = events
            .Where(e => e.EventType == AnalyticsEventType.CheckoutStarted)
            .Select(e => e.SessionId).Distinct().Count();
        FunnelCheckoutCompleted = events
            .Where(e => e.EventType == AnalyticsEventType.CheckoutCompleted)
            .Select(e => e.SessionId).Distinct().Count();

        // Conversion rates
        RateAtcFromSessions = Pct(FunnelAddToCart, FunnelSessions);
        RateCheckoutFromAtc = Pct(FunnelCheckoutStarted, FunnelAddToCart);
        RateCompletedFromCheckout = Pct(FunnelCheckoutCompleted, FunnelCheckoutStarted);

        // Device breakdown
        MobileVisitors = sessions.Count(s => s.DeviceType == "Mobile");
        DesktopVisitors = sessions.Count(s => s.DeviceType == "Desktop");
        TabletVisitors = sessions.Count(s => s.DeviceType == "Tablet");
    }

    // ─────────────────────────────────────────────────────────────────────
    // TOP PAGES — from AnalyticsEvents
    // ─────────────────────────────────────────────────────────────────────
    private async Task LoadTopPagesAsync(DateTime since)
    {
        var pageEvents = await _db.Set<AnalyticsEvent>()
            .AsNoTracking()
            .Where(e => e.Timestamp >= since &&
                       (e.EventType == AnalyticsEventType.PageView || e.EventType == AnalyticsEventType.ProductView))
            .Select(e => new { e.PageName, e.Path })
            .ToListAsync();

        TopPages = pageEvents
            .GroupBy(e => e.PageName ?? e.Path)
            .Select(g => (g.Key, g.Count()))
            .OrderByDescending(x => x.Item2)
            .Take(10)
            .ToList();
    }

    // ─────────────────────────────────────────────────────────────────────
    // TOP REFERRERS — from AnalyticsSessions
    // ─────────────────────────────────────────────────────────────────────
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

    // ─────────────────────────────────────────────────────────────────────
    // DAILY TREND — from pre-aggregated snapshots (FAST)
    // ─────────────────────────────────────────────────────────────────────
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

    // ─────────────────────────────────────────────────────────────────────
    // PRODUCT ANALYTICS — Fixed for SQLite (Client-side aggregation)
    // ─────────────────────────────────────────────────────────────────────
    private async Task LoadProductAnalyticsAsync(DateTime since)
    {
        var sinceStr = since.ToString("yyyy-MM-dd");

        // 1. Get raw data from DB
        var stats = await _db.Set<AnalyticsProductStats>()
            .AsNoTracking()
            .Where(s => string.Compare(s.SnapshotDate, sinceStr) >= 0)
            .ToListAsync();

        // 2. Perform aggregation in memory (LINQ to Objects)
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

    // ─────────────────────────────────────────────────────────────────────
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

// ── View model ─────────────────────────────────────────────────────────────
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