using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using ZamaneStore.Data;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Products;

public class DetailModel : PageModel
{
    private readonly AppDbContext _db;
    public DetailModel(AppDbContext db) => _db = db;

    public Product Product { get; private set; } = null!;
    public List<Product> RelatedProducts { get; private set; } = new();

    [BindProperty]
    public int Quantity { get; set; } = 1;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var product = await _db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id && p.IsActive);

        if (product is null) return NotFound();

        Product = product;

        // Related products (latest active, excluding current)
        RelatedProducts = await _db.Products
            .AsNoTracking()
            .Where(p => p.IsActive && p.Id != id)
            .OrderByDescending(p => p.CreatedAt)
            .Take(4)
            .ToListAsync();

        return Page();
    }

    public async Task<IActionResult> OnPostAddToCartAsync(int id, int quantity)
    {
        var product = await _db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id && p.IsActive);

        if (product is null || product.StockQuantity < quantity)
        {
            TempData["Error"] = "Product unavailable or insufficient stock.";
            return RedirectToPage(new { id });
        }

        // Load cart from session
        var cartJson = HttpContext.Session.GetString("cart") ?? "{}";
        var cart = JsonSerializer.Deserialize<Dictionary<string, int>>(cartJson) ?? new();

        var key = id.ToString();
        cart[key] = (cart.TryGetValue(key, out var existing) ? existing : 0) + quantity;

        HttpContext.Session.SetString("cart", JsonSerializer.Serialize(cart));

        TempData["Success"] = $"{product.Name} added to cart!";
        return RedirectToPage("/Cart/Index");
    }
}
