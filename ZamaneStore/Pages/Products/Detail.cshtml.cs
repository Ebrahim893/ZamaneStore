using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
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

    public string AddToCartKey { get; private set; } = string.Empty;

    // ── GET ───────────────────────────────────────────────────────────────
    public async Task<IActionResult> OnGetAsync(int id)
    {
        // Include الصور الإضافية بدل FindAsync العادية
        var product = await _db.Products
            .Include(p => p.Images.OrderBy(i => i.SortOrder))
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product is null || !product.IsActive) return NotFound();

        Product = product;

        AddToCartKey = Guid.NewGuid().ToString();
        TempData["ATC_Key_" + id] = AddToCartKey;

        return Page();
    }

    // ── POST: Add to Cart ─────────────────────────────────────────────────
    public async Task<IActionResult> OnPostAddToCartAsync(int id, string addToCartKey)
    {
        // Include الصور هنا برضو عشان المنتج يكون كامل
        var product = await _db.Products
            .Include(p => p.Images.OrderBy(i => i.SortOrder))
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product is null || !product.IsActive) return NotFound();

        if (Quantity < 1) Quantity = 1;
        if (Quantity > product.StockQuantity) Quantity = product.StockQuantity;

        // الكارت بيأخذ الصورة الرئيسية بس (ImagePath)
        CartSessionHelper.AddOrUpdate(HttpContext.Session, new CartItem
        {
            ProductId = product.Id,
            Name = product.Name,
            Price = product.Price,
            Quantity = Quantity,
            ImagePath = product.ImagePath
        });

        // ── Analytics ─────────────────────────────────────────────────────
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