using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Analytics.Services;

namespace ZamaneStore.Pages.Cart;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IAnalyticsService _analytics;

    public IndexModel(AppDbContext db, IAnalyticsService analytics)
    {
        _db = db;
        _analytics = analytics;
    }

    public List<CartItem> CartItems { get; private set; } = new();
    public decimal SubTotal { get; private set; }
    public string? Message { get; private set; }

    public void OnGet()
    {
        LoadCart();
        Message = TempData["CartMessage"] as string;
        // CartViewed is tracked by middleware (GET /Cart/Index)
    }

    public async Task<IActionResult> OnPostAddAsync(int productId, int quantity,
                                                    string? addToCartKey = null)
    {
        var product = await _db.Products.FindAsync(productId);
        if (product is null || !product.IsActive) return RedirectToPage();

        if (quantity < 1) quantity = 1;

        CartSessionHelper.AddOrUpdate(HttpContext.Session, new CartItem
        {
            ProductId = product.Id,
            Name = product.Name,
            Price = product.Price,
            Quantity = quantity,
            ImagePath = product.ImagePath
        });

        // Use provided key or generate one
        var idemKey = addToCartKey ?? Guid.NewGuid().ToString();
        var sessionId = AnalyticsService.ResolveSessionId(HttpContext);

        await _analytics.TrackEventAsync(new AnalyticsEvent
        {
            IdempotencyKey = idemKey,
            SessionId = sessionId,
            EventType = AnalyticsEventType.AddToCart,
            Path = "/Cart/Index",
            PageName = "Shopping Cart",
            Timestamp = DateTime.UtcNow,
            ProductId = product.Id,
            ProductName = product.Name,
            Quantity = quantity
        });

        TempData["CartMessage"] = $"'{product.Name}' added to cart!";
        return RedirectToPage();
    }

    public IActionResult OnPostUpdateQuantity(int productId, int quantity)
    {
        CartSessionHelper.UpdateQuantity(HttpContext.Session, productId, quantity);
        return RedirectToPage();
    }

    public IActionResult OnPostRemove(int productId)
    {
        CartSessionHelper.Remove(HttpContext.Session, productId);
        return RedirectToPage();
    }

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
