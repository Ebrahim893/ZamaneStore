using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Analytics.Services;
using ZamaneStore.Modules.Catalog.Models;
using ZamaneStore.Modules.Orders.Services; // ← أضف

namespace ZamaneStore.Pages.Products;

public class DetailModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IAnalyticsService _analytics;
    private readonly DiscountService _discounts; // ← أضف

    // ← عدّل الـ constructor
    public DetailModel(AppDbContext db, IAnalyticsService analytics, DiscountService discounts)
    {
        _db = db;
        _analytics = analytics;
        _discounts = discounts;
    }

    public Product Product { get; private set; } = null!;
    [BindProperty]
    public int Quantity { get; set; } = 1;
    public string AddToCartKey { get; private set; } = string.Empty;
    public DiscountedProduct? ActiveDiscount { get; private set; } // ← أضف

    public async Task<IActionResult> OnGetAsync(int id, string? name = null)
    {
        var product = await _db.Products
            .Include(p => p.Images.OrderBy(i => i.SortOrder))
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product is null || !product.IsActive) return NotFound();

        Product = product;
        AddToCartKey = Guid.NewGuid().ToString();
        TempData["ATC_Key_" + id] = AddToCartKey;

        // ← أضف بعد Product = product
        var discMap = await _discounts.GetActiveDiscountsAsync(new[] { product.Id });
        ActiveDiscount = discMap.TryGetValue(product.Id, out var d) ? d : null;

        return Page();
    }

    public async Task<IActionResult> OnPostAddToCartAsync(int id, string addToCartKey)
    {
        var product = await _db.Products
            .Include(p => p.Images.OrderBy(i => i.SortOrder))
            .FirstOrDefaultAsync(p => p.Id == id);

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

        var sessionId = AnalyticsService.ResolveSessionId(HttpContext);
        var idemKey = Guid.NewGuid().ToString();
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