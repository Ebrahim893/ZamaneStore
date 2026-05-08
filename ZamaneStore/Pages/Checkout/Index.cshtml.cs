// AFTER:
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Analytics.Services;
using ZamaneStore.Modules.Orders.Models;
using ZamaneStore.Modules.Shipping.Models;
using ZamaneStore.Modules.Shipping.Services;

namespace ZamaneStore.Pages.Checkout;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IShippingService _shipping;
    private readonly IAnalyticsService _analytics;

    public IndexModel(AppDbContext db, IShippingService shipping, IAnalyticsService analytics)
    {
        _db = db;
        _shipping = shipping;
        _analytics = analytics;
    }

    public List<CartItem> CartItems { get; private set; } = new();
    public List<Modules.Shipping.Models.ShippingRate> ShippingRates { get; private set; } = new();
    public decimal SubTotal { get; private set; }
    public decimal ShippingCost { get; private set; }
    public decimal TotalAmount { get; private set; }

    [BindProperty]
    public CheckoutInput Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        CartItems = CartSessionHelper.GetCart(HttpContext.Session);
        if (!CartItems.Any()) return RedirectToPage("/Cart/Index");

        ShippingRates = await _shipping.GetAllRatesAsync();
        SubTotal = CartItems.Sum(c => c.LineTotal);
        TotalAmount = SubTotal;

        // ✅ ADD THIS — track each cart item as a CheckoutStarted event
        var sessionId = AnalyticsService.ResolveSessionId(HttpContext);
        foreach (var item in CartItems)
        {
            await _analytics.TrackEventAsync(new AnalyticsEvent
            {
                IdempotencyKey = Guid.NewGuid().ToString(),
                SessionId = sessionId,
                EventType = AnalyticsEventType.CheckoutStarted,
                Path = "/Checkout/Index",
                PageName = "Checkout",
                Timestamp = DateTime.UtcNow,
                ProductId = item.ProductId,
                ProductName = item.Name,
                Quantity = item.Quantity
            });
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        CartItems = CartSessionHelper.GetCart(HttpContext.Session);
        if (!CartItems.Any()) return RedirectToPage("/Cart/Index");

        if (!ModelState.IsValid)
        {
            ShippingRates = await _shipping.GetAllRatesAsync();
            SubTotal = CartItems.Sum(c => c.LineTotal);
            return Page();
        }

        SubTotal = CartItems.Sum(c => c.LineTotal);
        ShippingCost = await _shipping.CalculateShippingAsync(Input.Governorate, SubTotal);
        TotalAmount = SubTotal + ShippingCost;

        // Find or create customer by WhatsApp
        var phone = Input.WhatsApp.Trim();
        var customer = await _db.Customers
            .FirstOrDefaultAsync(c => c.WhatsApp == phone);

        if (customer == null)
        {
            customer = new Customer
            {
                FullName = Input.FullName.Trim(),
                WhatsApp = phone,
                Governorate = Input.Governorate,
                Address = Input.Address.Trim(),
                PostalCode = Input.PostalCode?.Trim(),
                CreatedAt = DateTime.UtcNow
            };
            _db.Customers.Add(customer);
            await _db.SaveChangesAsync();
        }
        var order = new Modules.Orders.Models.Order
        {
            CustomerId = customer.Id,
            SubTotal = SubTotal,
            ShippingCost = ShippingCost,
            TotalAmount = TotalAmount,
            Status = Modules.Orders.Models.OrderStatus.Pending,
            PaymentMethod = "Cash on Delivery",
            Notes = Input.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow,
            Items = CartItems.Select(c => new Modules.Orders.Models.OrderItem
            {
                ProductId = c.ProductId,
                UnitPrice = c.Price,
                Quantity = c.Quantity
            }).ToList()
        };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        CartSessionHelper.ClearCart(HttpContext.Session);

        // ── Set CheckoutCompleted key in TempData ──────────────────────────
        // TempData survives exactly ONE redirect. The Confirmation page reads
        // this key and uses it as the idempotency key for the completion event.
        // A subsequent page refresh clears TempData → no double-counting.
        TempData["CheckoutKey_" + order.Id] = Guid.NewGuid().ToString();

        return RedirectToPage("/Checkout/Confirmation", new { orderId = order.Id });
    }
}

// Simple view-model for the checkout form used by the Razor page.
// Placed in the same namespace/file so the page can bind to it.
// You can move this to a dedicated folder (e.g. Modules/Checkout/Models or Pages/Checkout/Models)
// if you prefer a separate file.
public class CheckoutInput
{
    [Required]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [Display(Name = "WhatsApp")]
    public string WhatsApp { get; set; } = string.Empty;

    public string? PostalCode { get; set; }

    [Required]
    [Display(Name = "Governorate")]
    public string Governorate { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Address")]
    public string Address { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Notes { get; set; }
}
