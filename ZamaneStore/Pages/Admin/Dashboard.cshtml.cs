using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Admin;

[Authorize]
public class DashboardModel : PageModel
{
    private readonly AppDbContext _db;
    public DashboardModel(AppDbContext db) => _db = db;

    // ── Analytics ─────────────────────────────────────────────────────────
    public int TotalPageViews { get; private set; }
    public int UniqueVisitors { get; private set; }
    public int AddToCartEvents { get; private set; }
    public int CheckoutEvents { get; private set; }
    public double CartConversionRate { get; private set; }
    public double CheckoutConversionRate { get; private set; }

    // ── Orders ────────────────────────────────────────────────────────────
    public int TotalOrders { get; private set; }
    public decimal TotalRevenue { get; private set; }
    public int PendingOrders { get; private set; }
    public int TotalProducts { get; private set; }

    // ── Top Pages ─────────────────────────────────────────────────────────
    public List<(string Path, int Views)> TopPages { get; private set; } = new();

    // ── Recent Orders ─────────────────────────────────────────────────────
    public List<Order> RecentOrders { get; private set; } = new();

    // ─────────────────────────────────────────────────────────────────────
    public async Task OnGetAsync()
    {
        var since30 = DateTime.UtcNow.AddDays(-30);

        // ── Single analytics query ────────────────────────────────────────
        var logs = await _db.AnalyticsLogs
            .AsNoTracking()
            .Where(a => a.Timestamp >= since30)
            .Select(a => new { a.EventType, a.Path, a.SessionId })
            .ToListAsync();

        TotalPageViews = logs.Count(l => l.EventType == "PageView");
        UniqueVisitors = logs.Where(l => l.EventType == "PageView")
                              .Select(l => l.SessionId)
                              .Distinct().Count();
        AddToCartEvents = logs.Count(l => l.EventType == "AddToCart");
        CheckoutEvents = logs.Count(l => l.EventType == "Checkout");

        CartConversionRate = TotalPageViews > 0 ? Math.Round((double)AddToCartEvents / TotalPageViews * 100, 1) : 0;
        CheckoutConversionRate = AddToCartEvents > 0 ? Math.Round((double)CheckoutEvents / AddToCartEvents * 100, 1) : 0;

        TopPages = logs
            .Where(l => l.EventType == "PageView")
            .GroupBy(l => l.Path)
            .Select(g => (g.Key, g.Count()))
            .OrderByDescending(x => x.Item2)
            .Take(8)
            .ToList();

        // ── Order stats ───────────────────────────────────────────────────
        TotalOrders = await _db.Orders.CountAsync();

        // تعديل لحل مشكلة SQLite: جلب القيم أولاً ثم الجمع في الذاكرة
        var deliveredAmounts = await _db.Orders
            .Where(o => o.Status == OrderStatus.Delivered)
            .Select(o => (decimal?)o.TotalAmount)
            .ToListAsync();
        TotalRevenue = deliveredAmounts.Sum() ?? 0;

        PendingOrders = await _db.Orders.CountAsync(o => o.Status == OrderStatus.Pending);
        TotalProducts = await _db.Products.CountAsync(p => p.IsActive);

        // ── Recent 10 orders ──────────────────────────────────────────────
        RecentOrders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .OrderByDescending(o => o.CreatedAt)
            .Take(10)
            .ToListAsync();
    }
}