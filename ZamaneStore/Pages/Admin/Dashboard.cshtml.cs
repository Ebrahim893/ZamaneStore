using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;
using ZamaneStore.Modules.Analytics.Models;

namespace ZamaneStore.Pages.Admin;

[Authorize]
public class DashboardModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;

    // الحالات التي تعتبر مبيعات فعلية وتدخل في الحسابات المالية
    private readonly List<OrderStatus> ValidSalesStatuses = new()
    {
        OrderStatus.Confirmed,
        OrderStatus.Shipped,
        OrderStatus.Delivered
    };

    public DashboardModel(AppDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    public string ApiBaseUrl { get; private set; } = string.Empty;
    public string ApiKey { get; private set; } = string.Empty;

    public Dictionary<int, string> ProductNames { get; set; } = new();
    public Dictionary<int, string> CategoryNames { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public int Days { get; set; } = 30;

    // Financial KPIs
    public decimal GrossSales { get; private set; }
    public decimal NetSales { get; private set; }
    public decimal ShippingRevenue { get; private set; }
    public decimal AverageOrderValue { get; private set; }

    // Order Counts
    public int TotalOrders { get; private set; }
    public int PendingOrders { get; private set; }
    public int ConfirmedOrders { get; private set; }
    public int ShippedOrders { get; private set; }
    public int DeliveredOrders { get; private set; }

    public List<(string Date, decimal Revenue)> DailyTrend { get; private set; } = new();
    public List<ProductAnalyticsRow> TopProducts { get; private set; } = new();
    public List<Order> RecentOrders { get; private set; } = new();

    // Orders Analytics — Cart Abandonment
    public List<CartAbandonmentRow> CartAbandonment { get; private set; } = new();

    public async Task OnGetAsync()
    {
        ApiBaseUrl = _config["Analytics:ApiBaseUrl"] ?? string.Empty;
        ApiKey = _config["Analytics:ApiKey"] ?? string.Empty;

        ProductNames = await _db.Products.ToDictionaryAsync(p => p.Id, p => p.Name);
        CategoryNames = await _db.Categories.ToDictionaryAsync(c => c.Id, c => c.Name);

        var since = DateTime.UtcNow.Date.AddDays(-Days);

        await LoadFinancialKpisAsync(since);
        await LoadDailyTrendAsync(since);
        await LoadProductAnalyticsAsync(since);
        await LoadRecentOrdersAsync();
        await LoadCartAbandonmentAsync(since);   // ← NEW
    }

    private async Task LoadFinancialKpisAsync(DateTime since)
    {
        // جلب البيانات المالية (للطلبات المؤكدة، المشحونة، والموصلة)
        var validOrders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= since && ValidSalesStatuses.Contains(o.Status))
            .Select(o => new { o.SubTotal, o.ShippingCost, o.Status })
            .ToListAsync();

        // جلب جميع الطلبات (غير الملغاة) لحساب الأعداد
        var allActiveOrders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= since && o.Status != OrderStatus.Cancelled)
            .Select(o => new { o.Status })
            .ToListAsync();

        // حساب الأعداد
        TotalOrders = allActiveOrders.Count;
        PendingOrders = allActiveOrders.Count(o => o.Status == OrderStatus.Pending);
        ConfirmedOrders = allActiveOrders.Count(o => o.Status == OrderStatus.Confirmed);
        ShippedOrders = allActiveOrders.Count(o => o.Status == OrderStatus.Shipped);
        DeliveredOrders = allActiveOrders.Count(o => o.Status == OrderStatus.Delivered);

        // الحسابات المالية
        GrossSales = validOrders.Sum(o => o.SubTotal);
        NetSales = validOrders.Where(o => o.Status == OrderStatus.Delivered).Sum(o => o.SubTotal);
        ShippingRevenue = validOrders.Sum(o => o.ShippingCost);

        var confirmedCount = validOrders.Count(o => o.Status == OrderStatus.Confirmed);
        AverageOrderValue = confirmedCount > 0 ? NetSales / confirmedCount : 0;
    }

    private async Task LoadDailyTrendAsync(DateTime since)
    {
        var sinceStr = since.ToString("yyyy-MM-dd");
        var snapshots = await _db.Set<AnalyticsDailySnapshot>()
            .AsNoTracking()
            .Where(s => string.Compare(s.SnapshotDate, sinceStr) >= 0)
            .OrderBy(s => s.SnapshotDate)
            .Select(s => new { s.SnapshotDate, s.GrossSales })
            .ToListAsync();

        DailyTrend = snapshots
            .Select(s => (s.SnapshotDate, s.GrossSales))
            .ToList();
    }

    private async Task LoadProductAnalyticsAsync(DateTime since)
    {
        var rawOrderItems = await _db.OrderItems
            .AsNoTracking()
            .Where(oi => oi.Order.CreatedAt >= since && ValidSalesStatuses.Contains(oi.Order.Status))
            .Select(oi => new {
                oi.ProductId,
                ProductName = oi.Product.Name,
                oi.Quantity,
                oi.UnitPrice
            })
            .ToListAsync();

        TopProducts = rawOrderItems
            .GroupBy(oi => new { oi.ProductId, oi.ProductName })
            .Select(g => new ProductAnalyticsRow
            {
                ProductId = g.Key.ProductId,
                ProductName = g.Key.ProductName,
                UnitsSold = g.Sum(oi => oi.Quantity),
                Revenue = g.Sum(oi => oi.UnitPrice * oi.Quantity)
            })
            .OrderByDescending(r => r.Revenue)
            .Take(10)
            .ToList();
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

    /// <summary>
    /// Loads cart abandonment and conversion data from AnalyticsEvents.
    /// Equivalent to:
    ///   SELECT ProductName,
    ///          COUNT(CASE WHEN EventType='AddToCart'        THEN 1 END) AS AddedToCart,
    ///          COUNT(CASE WHEN EventType='CheckoutStarted'  THEN 1 END) AS ProceededToCheckout,
    ///          (AddedToCart - ProceededToCheckout)                      AS AbandonedCount,
    ///          (ProceededToCheckout / AddedToCart) * 100               AS ConversionRate
    ///   FROM AnalyticsEvents
    ///   WHERE EventType IN ('AddToCart','CheckoutStarted')
    ///   GROUP BY ProductName
    ///   ORDER BY AddedToCart DESC
    /// </summary>
    private async Task LoadCartAbandonmentAsync(DateTime since)
    {
        // Cart events
        var events = await _db.Set<AnalyticsEvent>()
            .AsNoTracking()
            .Where(e => e.Timestamp >= since &&
                        (e.EventType == "AddToCart" || e.EventType == "CheckoutStarted"))
            .Select(e => new { e.ProductName, e.EventType })
            .ToListAsync();

        // Order counts per product
        var orderCounts = await _db.OrderItems
            .AsNoTracking()
            .Where(oi => oi.Order.CreatedAt >= since && ValidSalesStatuses.Contains(oi.Order.Status))
            .GroupBy(oi => oi.Product.Name)
            .Select(g => new { ProductName = g.Key, TotalOrders = g.Select(oi => oi.OrderId).Distinct().Count() })
            .ToDictionaryAsync(x => x.ProductName, x => x.TotalOrders);

        CartAbandonment = events
            .GroupBy(e => e.ProductName)
            .Select(g =>
            {
                var added = g.Count(e => e.EventType == "AddToCart");
                var checkout = g.Count(e => e.EventType == "CheckoutStarted");
                var name = g.Key ?? "Unknown";
                return new CartAbandonmentRow
                {
                    ProductName = name,
                    TotalOrders = orderCounts.TryGetValue(name, out var cnt) ? cnt : 0,
                    AddedToCart = added,
                    ProceededToCheckout = checkout,
                    AbandonedCount = added - checkout,
                    ConversionRate = added == 0 ? 0 : Math.Round((double)checkout / added * 100, 1)
                };
            })
            .OrderByDescending(r => r.AddedToCart)
            .Take(10)
            .ToList();
    }
}

// ── Supporting row models ──────────────────────────────────────────────────────

public class ProductAnalyticsRow
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int UnitsSold { get; set; }
    public decimal Revenue { get; set; }
}

public class CartAbandonmentRow
{
    public string ProductName { get; set; } = string.Empty;
    public int TotalOrders { get; set; }
    public int AddedToCart { get; set; }
    public int ProceededToCheckout { get; set; }
    public int AbandonedCount { get; set; }
    public double ConversionRate { get; set; }
}