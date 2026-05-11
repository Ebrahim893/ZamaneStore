using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Modules.Orders.Services;

public class DealResult
{
    public Deal? AppliedDeal { get; set; }
    public decimal DiscountAmount { get; set; }
    public List<string> Messages { get; set; } = new(); // "Buy 2 Get 1 applied on Product X"
}

public class DealService
{
    private readonly AppDbContext _db;
    private const decimal MaxDiscountRatio = 0.80m; // سقف الخصم 80%

    public DealService(AppDbContext db) => _db = db;

    public async Task<DealResult> CalculateAsync(
        List<CartItem> cartItems,
        decimal subTotal)
    {
        var now = DateTime.UtcNow;

        var deals = await _db.Deals
            .AsNoTracking()
            .Include(d => d.Scopes)
            .Where(d =>
                d.IsActive &&
                (d.StartsAt == null || d.StartsAt <= now) &&
                (d.ExpiresAt == null || d.ExpiresAt >= now))
            .ToListAsync();

        if (!deals.Any()) return new DealResult();

        var productIds = cartItems.Select(c => c.ProductId).Distinct().ToList();
        var productCats = await _db.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.CategoryId })
            .ToDictionaryAsync(p => p.Id, p => p.CategoryId);

        decimal totalDiscount = 0;
        Deal? bestDeal = null;
        var messages = new List<string>();

        foreach (var deal in deals)
        {
            // جمع الـ items اللي بيغطيها الـ Deal
            var coveredItems = cartItems
                .Where(item =>
                {
                    var catId = productCats.TryGetValue(item.ProductId, out var c) ? c : 0;
                    return DealCoversItem(deal, item.ProductId, catId);
                })
                .ToList();

            if (!coveredItems.Any()) continue;

            bool isAllScope = deal.Scopes.Any(s => s.ScopeType == DealScopeType.All);

            if (isAllScope || deal.Scopes.Any(s => s.ScopeType == DealScopeType.Category))
            {
                // ── All Products أو Category: نجمع كل الـ items مع بعض ──────
                // نوسّع كل item لـ list من الأسعار
                var allUnitPrices = coveredItems
                    .SelectMany(item => Enumerable.Repeat(item.Price, item.Quantity))
                    .OrderBy(p => p)  // الأرخص هو اللي بياخد مجاناً
                    .ToList();

                int totalQty = allUnitPrices.Count;
                int cycle = deal.BuyQuantity + deal.GetQuantity;
                int freeQty = (totalQty / cycle) * deal.GetQuantity;

                if (freeQty <= 0) continue;

                // الـ free items هي الأرخص
                decimal itemDiscount = allUnitPrices.Take(freeQty).Sum();
                totalDiscount += itemDiscount;
                bestDeal ??= deal;

                messages.Add(
                    $"{deal.Name}: {freeQty} free item(s) " +
                    $"(Buy {deal.BuyQuantity} Get {deal.GetQuantity} — cheapest item(s) free)"
                );
            }
            else
            {
                // ── منتجات معينة: نحسب per product ──────────────────────────
                foreach (var item in coveredItems)
                {
                    int cycle = deal.BuyQuantity + deal.GetQuantity;
                    int freeQty = (item.Quantity / cycle) * deal.GetQuantity;

                    if (freeQty <= 0) continue;

                    decimal itemDiscount = freeQty * item.Price;
                    totalDiscount += itemDiscount;
                    bestDeal ??= deal;

                    messages.Add(
                        $"{deal.Name}: {freeQty} free item(s) on \"{item.Name}\" " +
                        $"(Buy {deal.BuyQuantity} Get {deal.GetQuantity})"
                    );
                }
            }
        }

        decimal maxAllowed = subTotal * MaxDiscountRatio;
        totalDiscount = Math.Min(totalDiscount, maxAllowed);

        return new DealResult
        {
            AppliedDeal = bestDeal,
            DiscountAmount = Math.Round(totalDiscount, 2),
            Messages = messages
        };
    }

    private static bool DealCoversItem(Deal deal, int productId, int categoryId)
    {
        foreach (var scope in deal.Scopes)
        {
            if (scope.ScopeType == DealScopeType.All) return true;
            if (scope.ScopeType == DealScopeType.Product && scope.ProductId == productId) return true;
            if (scope.ScopeType == DealScopeType.Category && scope.CategoryId == categoryId) return true;
        }
        return false;
    }
}