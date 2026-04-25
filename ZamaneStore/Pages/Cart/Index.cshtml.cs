using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Cart;

namespace ZamaneStore.Pages.Cart;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<CartItem> CartItems { get; private set; } = new();
    public decimal SubTotal { get; private set; }
    public string? Message { get; private set; }

    public void OnGet()
    {
        LoadCart();
        Message = TempData["CartMessage"] as string;
    }

    // ── Add item (called from product card forms) ─────────────────────────
    public async Task<IActionResult> OnPostAddAsync(int productId, int quantity = 1)
    {
        var product = await _db.Products.FindAsync(productId);
        if (product is null || !product.IsActive)
            return RedirectToPage();

        if (quantity < 1) quantity = 1;

        CartSessionHelper.AddOrUpdate(HttpContext.Session, new CartItem
        {
            ProductId = product.Id,
            Name = product.Name,
            Price = product.Price,
            Quantity = quantity,
            ImagePath = product.ImagePath
        });

        TempData["CartMessage"] = $"'{product.Name}' added to cart!";
        return RedirectToPage();
    }

    // ── Update quantity ───────────────────────────────────────────────────
    public IActionResult OnPostUpdateQuantity(int productId, int quantity)
    {
        CartSessionHelper.UpdateQuantity(HttpContext.Session, productId, quantity);
        return RedirectToPage();
    }

    // ── Remove item ───────────────────────────────────────────────────────
    public IActionResult OnPostRemove(int productId)
    {
        CartSessionHelper.Remove(HttpContext.Session, productId);
        return RedirectToPage();
    }

    // ── Clear entire cart ─────────────────────────────────────────────────
    public IActionResult OnPostClear()
    {
        CartSessionHelper.ClearCart(HttpContext.Session);
        return RedirectToPage();
    }

    private void LoadCart()
    {
        CartItems = CartSessionHelper.GetCart(HttpContext.Session);
        SubTotal = CartItems.Sum(c => c.LineTotal);
    }
}
