using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Catalog.Models;
using ZamaneStore.Modules.Orders.Services; // ← أضف

namespace ZamaneStore.Pages;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly DiscountService _discounts; // ← أضف

    // ← عدّل الـ constructor
    public IndexModel(AppDbContext db, DiscountService discounts)
    {
        _db = db;
        _discounts = discounts;
    }

    public List<Product> FeaturedProducts { get; private set; } = new();
    public List<Category> Categories { get; private set; } = new();
    public Dictionary<int, DiscountedProduct> Discounts { get; private set; } = new(); // ← أضف

    public async Task OnGetAsync()
    {
        FeaturedProducts = await _db.Products
            .AsNoTracking()
            .Where(p => p.IsActive && p.StockQuantity > 0)
            .OrderByDescending(p => p.CreatedAt)
            .Take(8)
            .ToListAsync();

        Categories = await _db.Categories
            .AsNoTracking()
            .ToListAsync();

        // ← أضف في الآخر بعد FeaturedProducts
        var productIds = FeaturedProducts.Select(p => p.Id).ToList();
        Discounts = await _discounts.GetActiveDiscountsAsync(productIds);
    }
}