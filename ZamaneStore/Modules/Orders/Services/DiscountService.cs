using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Modules.Orders.Services;

public class DiscountedProduct
{
    public int ProductId { get; set; }
    public decimal OriginalPrice { get; set; }
    public decimal DiscountedPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public string Label { get; set; } = string.Empty; // "20% off"
}

public class DiscountService
{
    private readonly AppDbContext _db;
    public DiscountService(AppDbContext db) => _db = db;

    /// <summary>
    /// يرجع dictionary من ProductId → DiscountedProduct
    /// لكل منتج عليه خصم نشط
    /// </summary>
    public async Task<Dictionary<int, DiscountedProduct>> GetActiveDiscountsAsync(
        IEnumerable<int> productIds)
    {
        var now = DateTime.UtcNow;
        var ids = productIds.Distinct().ToList();
        var result = new Dictionary<int, DiscountedProduct>();

        if (!ids.Any()) return result;

        // جلب الـ CategoryId لكل منتج
        var productInfo = await _db.Products
            .AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.Price, p.CategoryId })
            .ToDictionaryAsync(p => p.Id);

        // جلب كل الـ Discounts النشطة مع الـ Scopes
        var discounts = await _db.Discounts
            .AsNoTracking()
            .Include(d => d.Scopes)
            .Where(d =>
                d.IsActive &&
                (d.StartsAt == null || d.StartsAt <= now) &&
                (d.ExpiresAt == null || d.ExpiresAt >= now))
            .ToListAsync();

        if (!discounts.Any()) return result;

        foreach (var productId in ids)
        {
            if (!productInfo.TryGetValue(productId, out var info)) continue;

            // ابحث عن أفضل خصم ينطبق على المنتج ده
            Discount? bestDiscount = null;
            decimal bestAmount = 0;

            foreach (var discount in discounts)
            {
                bool covers = discount.Scopes.Any(s =>
                    (s.ScopeType == DiscountScopeType.Product && s.ProductId == productId) ||
                    (s.ScopeType == DiscountScopeType.Category && s.CategoryId == info.CategoryId));

                if (!covers) continue;

                decimal amount = discount.DiscountType == DiscountType.Percentage
                    ? Math.Round(info.Price * discount.DiscountValue / 100, 2)
                    : discount.DiscountValue;

                amount = Math.Min(amount, info.Price);

                if (amount > bestAmount)
                {
                    bestAmount = amount;
                    bestDiscount = discount;
                }
            }

            if (bestDiscount == null || bestAmount <= 0) continue;

            result[productId] = new DiscountedProduct
            {
                ProductId = productId,
                OriginalPrice = info.Price,
                DiscountedPrice = info.Price - bestAmount,
                DiscountAmount = bestAmount,
                Label = bestDiscount.DiscountType == DiscountType.Percentage
                                  ? $"{bestDiscount.DiscountValue:N0}% off"
                                  : $"EGP {bestDiscount.DiscountValue:N0} off"
            };
        }

        return result;
    }
}