using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Modules.Orders.Models;
using ZamaneStore.Modules.Shipping.Models;
using ZamaneStore.Modules.Shipping.Services;

namespace ZamaneStore.Pages.Checkout;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IShippingService _shipping;

    public IndexModel(AppDbContext db, IShippingService shipping)
    {
        _db = db;
        _shipping = shipping;
    }

    // ── View data ─────────────────────────────────────────────────────────
    public List<CartItem> CartItems { get; private set; } = new();
    public List<ShippingRate> ShippingRates { get; private set; } = new();
    public decimal SubTotal { get; private set; }
    public decimal ShippingCost { get; private set; }
    public decimal TotalAmount { get; private set; }

    // ── Form input ────────────────────────────────────────────────────────
    [BindProperty]
    public CheckoutInput Input { get; set; } = new();

    // ─────────────────────────────────────────────────────────────────────
    public async Task<IActionResult> OnGetAsync()
    {
        CartItems = CartSessionHelper.GetCart(HttpContext.Session);
        if (!CartItems.Any())
            return RedirectToPage("/Cart/Index");

        ShippingRates = await _shipping.GetAllRatesAsync();
        SubTotal = CartItems.Sum(c => c.LineTotal);
        ShippingCost = 0;     // shown as "calculated" until governorate is chosen
        TotalAmount = SubTotal;

        return Page();
    }

    // ── POST: Place order ─────────────────────────────────────────────────
    public async Task<IActionResult> OnPostAsync()
    {
        CartItems = CartSessionHelper.GetCart(HttpContext.Session);

        if (!CartItems.Any())
            return RedirectToPage("/Cart/Index");

        if (!ModelState.IsValid)
        {
            ShippingRates = await _shipping.GetAllRatesAsync();
            SubTotal = CartItems.Sum(c => c.LineTotal);
            return Page();
        }

        // ── Calculate shipping ────────────────────────────────────────────
        SubTotal = CartItems.Sum(c => c.LineTotal);
        ShippingCost = await _shipping.CalculateShippingAsync(Input.Governorate, SubTotal);
        TotalAmount = SubTotal + ShippingCost;

        // ── Persist customer ──────────────────────────────────────────────
        var customer = new Customer
        {
            FullName = Input.FullName.Trim(),
            WhatsApp = Input.WhatsApp.Trim(),
            Governorate = Input.Governorate,
            Address = Input.Address.Trim(),
            PostalCode = Input.PostalCode?.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        _db.Customers.Add(customer);
        await _db.SaveChangesAsync();   // get the Customer.Id

        // ── Persist order ─────────────────────────────────────────────────
        var order = new Order
        {
            CustomerId = customer.Id,
            SubTotal = SubTotal,
            ShippingCost = ShippingCost,
            TotalAmount = TotalAmount,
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
        await _db.SaveChangesAsync();

        // ── Clear cart ────────────────────────────────────────────────────
        CartSessionHelper.ClearCart(HttpContext.Session);

        return RedirectToPage("/Checkout/Confirmation", new { orderId = order.Id });
    }
}

// ── Strongly-typed form input ─────────────────────────────────────────────
public class CheckoutInput
{
    [Required(ErrorMessage = "Full name is required.")]
    [MaxLength(100)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "WhatsApp number is required.")]
    [MaxLength(20)]
    [Phone(ErrorMessage = "Enter a valid phone number.")]
    [Display(Name = "WhatsApp Number")]
    public string WhatsApp { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select your governorate.")]
    public string Governorate { get; set; } = string.Empty;

    [Required(ErrorMessage = "Delivery address is required.")]
    [MaxLength(500)]
    [Display(Name = "Delivery Address")]
    public string Address { get; set; } = string.Empty;

    [MaxLength(10)]
    [Display(Name = "Postal Code")]
    public string? PostalCode { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }
}
