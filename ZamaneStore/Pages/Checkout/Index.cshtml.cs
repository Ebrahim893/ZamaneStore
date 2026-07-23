using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Analytics.Services;
using ZamaneStore.Modules.Orders.Models;
using ZamaneStore.Modules.Shipping.Services;
using ZamaneStore.Modules.Orders.Services;

namespace ZamaneStore.Pages.Checkout;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IShippingService _shipping;
    private readonly IAnalyticsService _analytics;
    private readonly DealService _deals;
    private readonly DiscountService _discounts; // ← أضف

    public IndexModel(AppDbContext db, IShippingService shipping,
                      IAnalyticsService analytics, DealService deals,
                      DiscountService discounts) // ← أضف
    {
        _db = db;
        _shipping = shipping;
        _analytics = analytics;
        _deals = deals;
        _discounts = discounts; // ← أضف
    }

    public List<CartItem> CartItems { get; private set; } = new();
    public List<Modules.Shipping.Models.ShippingRate> ShippingRates { get; private set; } = new();
    public decimal SubTotal { get; private set; }
    public decimal ShippingCost { get; private set; }
    public decimal TotalAmount { get; private set; }
    public DealResult DealResult { get; private set; } = new();
    public decimal ProductDiscountTotal { get; private set; }


    [BindProperty]
    public CheckoutInput Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        CartItems = CartSessionHelper.GetCart(HttpContext.Session);
        if (!CartItems.Any()) return RedirectToPage("/Cart/Index");

        ShippingRates = await _shipping.GetAllRatesAsync();
        SubTotal = CartItems.Sum(c => c.LineTotal);
        DealResult = await _deals.CalculateAsync(CartItems, SubTotal);

        var productIds = CartItems.Select(c => c.ProductId).ToList();
        var discountMap = await _discounts.GetActiveDiscountsAsync(productIds);
        ProductDiscountTotal = CartItems.Sum(item =>
            discountMap.TryGetValue(item.ProductId, out var d)
                ? d.DiscountAmount * item.Quantity
                : 0);

        TotalAmount = SubTotal - DealResult.DiscountAmount;

        // ── Tracking: استخدم المفتاح اللي اتولّد في الـ Cart ──
        var sessionId = AnalyticsService.ResolveSessionId(HttpContext);
        foreach (var item in CartItems)
        {
            var key = $"CheckoutStarted_{item.ProductId}";
            var idemKey = HttpContext.Session.GetString(key);

            if (!string.IsNullOrEmpty(idemKey))
            {
                await _analytics.TrackEventAsync(new AnalyticsEvent
                {
                    IdempotencyKey = idemKey,
                    SessionId = sessionId,
                    EventType = AnalyticsEventType.CheckoutStarted,
                    Path = "/Checkout/Index",
                    PageName = "Checkout",
                    Timestamp = DateTime.UtcNow,
                    ProductId = item.ProductId,
                    ProductName = item.Name,
                    Quantity = item.Quantity
                });

                // امسح المفتاح بعد ما تسجّله
                HttpContext.Session.Remove(key);
            }
        }

        return Page();
    }

    // ── AJAX: التحقق من الكود ─────────────────────────────────────────────
    public async Task<IActionResult> OnPostValidatePromoAsync(string code, decimal subtotal)
    {
        if (string.IsNullOrWhiteSpace(code))
            return new JsonResult(new { success = false, message = "Please enter a promo code." });

        var promo = await _db.PromoCodes
            .FirstOrDefaultAsync(p => p.Code.ToUpper() == code.ToUpper().Trim() && p.IsActive);

        if (promo == null)
            return new JsonResult(new { success = false, message = "Invalid or expired promo code." });

        if (promo.ExpiresAt.HasValue && promo.ExpiresAt < DateTime.UtcNow)
            return new JsonResult(new { success = false, message = "This promo code has expired." });

        if (promo.MaxUses.HasValue && promo.UsedCount >= promo.MaxUses)
            return new JsonResult(new { success = false, message = "This promo code has reached its usage limit." });

        if (subtotal < promo.MinOrderAmount)
            return new JsonResult(new
            {
                success = false,
                message = $"Minimum order amount for this code is EGP {promo.MinOrderAmount:N0}."
            });

        var discount = promo.DiscountType == DiscountType.Percentage
            ? Math.Round(subtotal * promo.DiscountValue / 100, 2)
            : promo.DiscountValue;

        discount = Math.Min(discount, subtotal);

        return new JsonResult(new
        {
            success = true,
            discount = discount,
            discountText = promo.DiscountType == DiscountType.Percentage
                           ? $"{promo.DiscountValue:N0}% off"
                           : $"EGP {promo.DiscountValue:N0} off",
            message = "Promo code applied successfully!"
        });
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

        // ── حساب الـ Deal أوتوماتيك ──────────────────────────────────────────
        var dealResult = await _deals.CalculateAsync(CartItems, SubTotal);
        decimal dealDiscount = dealResult.DiscountAmount;

        // ── التحقق من الكود في السيرفر (أمان) ────────────────────────────
        decimal discountAmount = 0;
        PromoCode? promoCode = null;

        if (!string.IsNullOrWhiteSpace(Input.PromoCode))
        {
            promoCode = await _db.PromoCodes
                .FirstOrDefaultAsync(p =>
                    p.Code.ToUpper() == Input.PromoCode.ToUpper().Trim() &&
                    p.IsActive);

            if (promoCode != null &&
                (!promoCode.ExpiresAt.HasValue || promoCode.ExpiresAt >= DateTime.UtcNow) &&
                (!promoCode.MaxUses.HasValue || promoCode.UsedCount < promoCode.MaxUses) &&
                SubTotal >= promoCode.MinOrderAmount)
            {
                discountAmount = promoCode.DiscountType == DiscountType.Percentage
                    ? Math.Round(SubTotal * promoCode.DiscountValue / 100, 2)
                    : promoCode.DiscountValue;

                discountAmount = Math.Min(discountAmount, SubTotal);
            }
        }

        // ── حساب الـ Product Discounts ────────────────────────────────────────
        var productIds = CartItems.Select(c => c.ProductId).ToList();
        var discountMap = await _discounts.GetActiveDiscountsAsync(productIds);
        decimal productDiscountTotal = 0;

        foreach (var item in CartItems)
        {
            if (discountMap.TryGetValue(item.ProductId, out var disc))
                productDiscountTotal += disc.DiscountAmount * item.Quantity;
        }

        // ── السقف الكلي 80% ───────────────────────────────────────────────────
        decimal totalDiscount = Math.Min(
            discountAmount + dealDiscount + productDiscountTotal,
            SubTotal * 0.80m);

        TotalAmount = SubTotal - totalDiscount + ShippingCost;

        // ── Find or create customer ───────────────────────────────────────
        var phone = Input.WhatsApp.Trim();
        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.WhatsApp == phone);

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

        var order = new Order
        {
            CustomerId = customer.Id,
            SubTotal = SubTotal,
            DealId = dealResult.AppliedDeal?.Id,
            DealDiscountAmount = dealDiscount,
            ProductDiscountAmount = productDiscountTotal, // ← أضف
            DiscountAmount = discountAmount,
            ShippingCost = ShippingCost,
            TotalAmount = TotalAmount,
            PromoCodeId = promoCode?.Id,
            Status = OrderStatus.Pending,
            PaymentMethod = "Cash on Delivery",
            Notes = Input.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow,
            Items = CartItems.Select(c => new OrderItem
            {
                ProductId = c.ProductId,
                UnitPrice = c.Price,
                Quantity = c.Quantity
            }).ToList()
        };
        _db.Orders.Add(order);

        if (promoCode != null)
            promoCode.UsedCount++;

        await _db.SaveChangesAsync();

        CartSessionHelper.ClearCart(HttpContext.Session);

        var checkoutKey = Guid.NewGuid().ToString();
        TempData["CheckoutKey_" + order.ConfirmationToken] = checkoutKey;

        return RedirectToPage("/Checkout/Confirmation", routeValues: new { token = order.ConfirmationToken });


    }
}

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

    public string? PromoCode { get; set; }
}