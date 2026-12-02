using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Modules.Catalog.Services;

namespace ZamaneStore.Pages;

public class WishlistModel : PageModel
{
    private readonly IProductService _products;

    public WishlistModel(IProductService products)
    {
        _products = products;
    }

    public List<WishlistItem> Items { get; set; } = new();

    public void OnGet()
    {
        Items = WishlistHelper.GetWishlist(HttpContext);
    }

    // ── Remove from wishlist (AJAX) ────────────────────────────────────────
    public IActionResult OnPostRemove(int productId)
    {
        WishlistHelper.Remove(HttpContext, productId);
        return new OkResult();
    }

    // ── Add to cart from wishlist ──────────────────────────────────────────
    public async Task<IActionResult> OnPostAddToCart(int productId)
    {
        var product = await _products.GetByIdAsync(productId);
        if (product is null) return NotFound();

        var cartItem = new CartItem
        {
            ProductId = product.Id,
            Name = product.Name,
            Price = product.Price,
            Quantity = 1,
            ImagePath = product.ImagePath
        };

        CartSessionHelper.AddOrUpdate(HttpContext, cartItem);
        return RedirectToPage("/Cart/Index");
    }
}
