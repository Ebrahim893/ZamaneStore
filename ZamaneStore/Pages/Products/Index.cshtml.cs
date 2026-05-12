using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Catalog.Models;
using ZamaneStore.Modules.Orders.Services; // ← أضف الـ using ده

namespace ZamaneStore.Pages.Products;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly DiscountService _discounts; // ← أضف الـ field ده

    // ← عدّل الـ constructor يقبل DiscountService
    public IndexModel(AppDbContext db, DiscountService discounts)
    {
        _db = db;
        _discounts = discounts;
    }

    public List<Product> Products { get; private set; } = new();
    public string? SearchTerm { get; private set; }
    public int TotalCount { get; private set; }
    public int? CategoryId { get; private set; }
    public string? CategoryName { get; private set; }
    public Dictionary<int, DiscountedProduct> Discounts { get; private set; } = new(); // ← أضف الـ property ده

    public async Task OnGetAsync(string? q, int? categoryId)
    {
        SearchTerm = q?.Trim();
        CategoryId = categoryId;

        var query = _db.Products
            .AsNoTracking()
            .Where(p => p.IsActive);

        if (categoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == categoryId.Value);
            CategoryName = await _db.Categories
                .Where(c => c.Id == categoryId.Value)
                .Select(c => c.Name)
                .FirstOrDefaultAsync();
        }

        if (!string.IsNullOrEmpty(SearchTerm))
        {
            var lowerSearch = SearchTerm.ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(lowerSearch)
                                  || (p.Description != null && p.Description.ToLower().Contains(lowerSearch)));
        }

        TotalCount = await query.CountAsync();
        Products = await query
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        // ← أضف السطرين دول في الآخر بعد ما Products اتملت
        var productIds = Products.Select(p => p.Id).ToList();
        Discounts = await _discounts.GetActiveDiscountsAsync(productIds);
    }
}