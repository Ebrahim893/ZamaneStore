using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using ZamaneStore.Data;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Cart;

public class CartItem
{
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public string? ImagePath { get; set; }
    public decimal LineTotal => Price * Quantity;
    public int MaxStock { get; set; }
}

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<CartItem> CartItems { get; private set; } = new();
    public decimal SubTotal => CartItems.Sum(c => c.LineTotal);

    public async Task OnGetAsync()
    {
        await LoadCartAsync();
    }

    // Add to cart (called from product pages)
    public async Task<IActionResult> OnPostAddAsync(int productId, int quantity = 1)
    {
        var product = await _db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == productId && p.IsActive);

        if (product is null)
        {
            TempData["Error"] = "Product not found.";
            return RedirectToPage();
        }

        var cart = GetCartDict();
        var key = productId.ToString();
        var current = cart.TryGetValue(key, out var v) ? v : 0;
        cart[key] = Math.Min(current + quantity, product.StockQuantity);

        SaveCart(cart);
        TempData["Success"] = $"{product.Name} added to cart.";
        return RedirectToPage();
    }

    // Update quantity
    public async Task<IActionResult> OnPostUpdateAsync(int productId, int quantity)
    {
        if (quantity <= 0)
            return await OnPostRemoveAsync(productId);

        var product = await _db.Products.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == productId);

        var cart = GetCartDict();
        var key = productId.ToString();
        if (product is not null)
            cart[key] = Math.Min(quantity, product.StockQuantity);

        SaveCart(cart);
        return RedirectToPage();
    }

    // Remove item
    public Task<IActionResult> OnPostRemoveAsync(int productId)
    {
        var cart = GetCartDict();
        cart.Remove(productId.ToString());
        SaveCart(cart);
        TempData["Success"] = "Item removed from cart.";
        return Task.FromResult<IActionResult>(RedirectToPage());
    }

    // Clear cart
    public IActionResult OnPostClear()
    {
        HttpContext.Session.Remove("cart");
        return RedirectToPage();
    }

    private async Task LoadCartAsync()
    {
        var cart = GetCartDict();
        if (!cart.Any()) return;

        var ids = cart.Keys.Select(int.Parse).ToList();
        var products = await _db.Products
            .AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToListAsync();

        foreach (var p in products)
        {
            var qty = cart.TryGetValue(p.Id.ToString(), out var q) ? q : 1;
            CartItems.Add(new CartItem
            {
                ProductId = p.Id,
                Name = p.Name,
                Price = p.Price,
                Quantity = qty,
                ImagePath = p.ImagePath,
                MaxStock = p.StockQuantity
            });
        }
    }

    private Dictionary<string, int> GetCartDict()
    {
        var json = HttpContext.Session.GetString("cart") ?? "{}";
        return JsonSerializer.Deserialize<Dictionary<string, int>>(json) ?? new();
    }

    private void SaveCart(Dictionary<string, int> cart)
        => HttpContext.Session.SetString("cart", JsonSerializer.Serialize(cart));
}