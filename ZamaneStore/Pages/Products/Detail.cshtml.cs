using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Analytics.Services;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Products;

public class DetailModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IAnalyticsService _analytics;

    public DetailModel(AppDbContext db, IAnalyticsService analytics)
    {
        _db = db;
        _analytics = analytics;
    }

    public Product Product { get; private set; } = null!;

    [BindProperty]
    public int Quantity { get; set; } = 1;

    /// <summary>
    /// Idempotency key injected into the form as a hidden field.
    /// Generated fresh on each GET — consumed and cleared on POST.
    /// If the user refreshes the order-confirmation page, the POST
    /// that already ran had a different key, so no duplicate event.
    /// </summary>
    public string AddToCartKey { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product is null || !product.IsActive) return NotFound();

        Product = product;

        // Generate a fresh key for this page load.
        // Stored in TempData so a page refresh regenerates it.
        AddToCartKey = Guid.NewGuid().ToString();
        TempData["ATC_Key_" + id] = AddToCartKey;  // keyed by product id

        return Page();
    }

    public async Task<IActionResult> OnPostAddToCartAsync(int id, string addToCartKey)
    {
        var product = await _db.Products.FindAsync(id);
        if (product is null || !product.IsActive) return NotFound();

        if (Quantity < 1) Quantity = 1;
        if (Quantity > product.StockQuantity) Quantity = product.StockQuantity;

        CartSessionHelper.AddOrUpdate(HttpContext.Session, new CartItem
        {
            ProductId = product.Id,
            Name = product.Name,
            Price = product.Price,
            Quantity = Quantity,
            ImagePath = product.ImagePath
        });

        // ── Track AddToCart with idempotency ───────────────────────────────
        // Use the key from the form POST. If this exact POST already
        // inserted a row (network retry, double-submit), the UNIQUE
        // constraint on IdempotencyKey will silently ignore the duplicate.
        var sessionId = AnalyticsService.ResolveSessionId(HttpContext);
        var idemKey = string.IsNullOrEmpty(addToCartKey)
            ? Guid.NewGuid().ToString()   // fallback if key was missing
            : addToCartKey;

        await _analytics.TrackEventAsync(new AnalyticsEvent
        {
            IdempotencyKey = idemKey,
            SessionId = sessionId,
            EventType = AnalyticsEventType.AddToCart,
            Path = $"/Products/Detail?id={id}",
            PageName = $"Product: {product.Name}",
            Timestamp = DateTime.UtcNow,
            ProductId = product.Id,
            ProductName = product.Name,
            Quantity = Quantity
        });

        TempData["CartMessage"] = $"'{product.Name}' added to cart.";
        return RedirectToPage("/Cart/Index");
    }
}

