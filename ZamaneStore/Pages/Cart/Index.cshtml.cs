using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Analytics.Services;
using ZamaneStore.Modules.Orders.Services;

namespace ZamaneStore.Pages.Cart;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IAnalyticsService _analytics;
    private readonly DiscountService _discounts;

    public IndexModel(AppDbContext db, IAnalyticsService analytics, DiscountService discounts)
    {
        _db = db;
        _analytics = analytics;
        _discounts = discounts;
    }

    public List<CartItem> CartItems { get; private set; } = new();
    public decimal SubTotal { get; private set; }
    public decimal DiscountTotal { get; private set; }
    public decimal SubTotalAfterDiscount { get; private set; }
    public string? Message { get; private set; }

    public Dictionary<int, DiscountedProduct> Discounts { get; private set; } = new();

    public async Task OnGetAsync()
    {
        await LoadCartAsync();
        Message = TempData["CartMessage"] as string;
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

        var idemKey = Guid.NewGuid().ToString();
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
    public IActionResult OnPostProceedToCheckout()
    {
        var cart = CartSessionHelper.GetCart(HttpContext.Session);
        foreach (var item in cart)
        {
            var key = $"CheckoutStarted_{item.ProductId}";
            HttpContext.Session.SetString(key, Guid.NewGuid().ToString());
        }
        return RedirectToPage("/Checkout/Index");
    }
    private async Task LoadCartAsync()
    {
        CartItems = CartSessionHelper.GetCart(HttpContext.Session);
        SubTotal = CartItems.Sum(c => c.LineTotal);

        if (CartItems.Any())
        {
            var productIds = CartItems.Select(c => c.ProductId).ToList();
            Discounts = await _discounts.GetActiveDiscountsAsync(productIds);

            DiscountTotal = CartItems.Sum(item =>
                Discounts.TryGetValue(item.ProductId, out var d)
                    ? d.DiscountAmount * item.Quantity
                    : 0);
        }

        SubTotalAfterDiscount = SubTotal - DiscountTotal;
    }
}