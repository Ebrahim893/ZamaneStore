using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<Product> FeaturedProducts { get; private set; } = new();
    public List<Category> Categories { get; private set; } = new();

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
    }
}
