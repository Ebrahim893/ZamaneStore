using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Admin;


public class DashboardModel : PageModel
{
    private readonly AppDbContext _db;
    public DashboardModel(AppDbContext db) => _db = db;

    // ── Analytics Funnel ──────────────────────────────────────────────
    public int TotalPageViews { get; private set; }
    public int UniqueVisitors { get; private set; }
    public int AddToCartEvents { get; private set; }
    public int CheckoutEvents { get; private set; }

    public double CartConversionRate { get; private set; }   // PageViews → Cart
    public double CheckoutConversionRate { get; private set; }   // Cart → Checkout

    // ── Orders ────────────────────────────────────────────────────────
    public int TotalOrders { get; private set; }
    public decimal TotalRevenue { get; private set; }
    public int PendingOrders { get; private set; }

    // ── Top Pages ─────────────────────────────────────────────────────
    public List<(string Path, int Views)> TopPages { get; private set; } = new();

    // ── Daily Traffic (last 7 days) ───────────────────────────────────
    public List<(string Date, int Views)> DailyTraffic { get; private set; } = new();

    public async Task OnGetAsync()
    {
        var since = DateTime.UtcNow.AddDays(-30);   // last 30 days window

        var logs = await _db.AnalyticsLogs
            .AsNoTracking()
            .Where(a => a.Timestamp >= since)
            .Select(a => new { a.EventType, a.Path, a.SessionId, a.Timestamp })
            .ToListAsync();

        // ── Funnel metrics ─────────────────────────────────────────────
        TotalPageViews = logs.Count(l => l.EventType == "PageView");
        UniqueVisitors = logs.Where(l => l.EventType == "PageView")
                             .Select(l => l.SessionId)
                             .Distinct().Count();
        AddToCartEvents = logs.Count(l => l.EventType == "AddToCart");
        CheckoutEvents = logs.Count(l => l.EventType == "Checkout");

        CartConversionRate = TotalPageViews > 0 ? Math.Round((double)AddToCartEvents / TotalPageViews * 100, 1) : 0;
        CheckoutConversionRate = AddToCartEvents > 0 ? Math.Round((double)CheckoutEvents / AddToCartEvents * 100, 1) : 0;

        // ── Top pages ──────────────────────────────────────────────────
        TopPages = logs
            .Where(l => l.EventType == "PageView")
            .GroupBy(l => l.Path)
            .Select(g => (g.Key, g.Count()))
            .OrderByDescending(x => x.Item2)
            .Take(10)
            .ToList();

        // ── Daily traffic last 7 days ──────────────────────────────────
        var last7 = DateTime.UtcNow.AddDays(-7);
        DailyTraffic = logs
            .Where(l => l.Timestamp >= last7 && l.EventType == "PageView")
            .GroupBy(l => l.Timestamp.Date.ToString("MMM dd"))
            .Select(g => (g.Key, g.Count()))
            .OrderBy(x => x.Item1)
            .ToList();

        // ── Order metrics ──────────────────────────────────────────────
        TotalOrders = await _db.Orders.CountAsync();

        // جلب البيانات أولاً للذاكرة ثم الحساب لتجنب مشكلة SQLite
        var orderAmounts = await _db.Orders.Select(o => o.TotalAmount).ToListAsync();
        TotalRevenue = orderAmounts.Sum();

        PendingOrders = await _db.Orders.CountAsync(o => o.Status == OrderStatus.Pending);
    }
}