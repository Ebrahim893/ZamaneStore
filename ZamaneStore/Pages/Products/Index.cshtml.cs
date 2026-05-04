using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Products;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<Product> Products { get; private set; } = new();
    public string? SearchTerm { get; private set; }
    public int TotalCount { get; private set; }
    public int? CategoryId { get; private set; }       
    public string? CategoryName { get; private set; }

    public async Task OnGetAsync(string? q, int? categoryId)
    {
        SearchTerm = q?.Trim();
        CategoryId = categoryId;

        var query = _db.Products
            .AsNoTracking()
            .Where(p => p.IsActive);

        // ── فلتر الكاتيجوري ──────────────────────────────
        if (categoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == categoryId.Value);

            // اختياري: اجيب اسم الكاتيجوري للعرض في الهيدر
            CategoryName = await _db.Categories
                .Where(c => c.Id == categoryId.Value)
                .Select(c => c.Name)
                .FirstOrDefaultAsync();
        }

        // ── فلتر البحث ───────────────────────────────────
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
    }

}
