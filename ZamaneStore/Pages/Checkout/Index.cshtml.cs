using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;
using ZamaneStore.Modules.Shipping.Services;

namespace ZamaneStore.Pages.Checkout;

public class CheckoutInputModel
{
    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(20), Phone]
    public string WhatsApp { get; set; } = string.Empty;

    [Required]
    public string Governorate { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Address { get; set; } = string.Empty;

    [MaxLength(10)]
    public string? PostalCode { get; set; }

    public string? Notes { get; set; }
}

public class CartSummaryItem
{
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public string? ImagePath { get; set; }
    public decimal LineTotal => Price * Quantity;
}

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IShippingService _shipping;

    public IndexModel(AppDbContext db, IShippingService shipping)
    {
        _db = db;
        _shipping = shipping;
    }

    [BindProperty]
    public CheckoutInputModel Input { get; set; } = new();

    public List<CartSummaryItem> CartItems { get; private set; } = new();
    public Dictionary<string, decimal> ShippingRates { get; private set; } = new();

    public decimal SubTotal { get; private set; }
    public decimal ShippingCost { get; private set; }
    public decimal TotalAmount => SubTotal + ShippingCost;

    public async Task<IActionResult> OnGetAsync()
    {
        await LoadAsync();
        if (!CartItems.Any())
            return RedirectToPage("/Cart/Index");
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadAsync();

        if (!CartItems.Any())
            return RedirectToPage("/Cart/Index");

        if (!ModelState.IsValid)
            return Page();

        // Recalculate shipping for selected governorate
        ShippingCost = await _shipping.CalculateShippingAsync(Input.Governorate, SubTotal);

        // Create or find customer
        var customer = await _db.Customers
            .FirstOrDefaultAsync(c => c.WhatsApp == Input.WhatsApp);

        if (customer is null)
        {
            customer = new Customer
            {
                FullName = Input.FullName,
                WhatsApp = Input.WhatsApp,
                Governorate = Input.Governorate,
                Address = Input.Address,
                PostalCode = Input.PostalCode
            };
            _db.Customers.Add(customer);
            await _db.SaveChangesAsync();
        }
        else
        {
            // Update address info
            customer.FullName = Input.FullName;
            customer.Governorate = Input.Governorate;
            customer.Address = Input.Address;
        }

        // Create order
        var order = new Order
        {
            CustomerId = customer.Id,
            SubTotal = SubTotal,
            ShippingCost = ShippingCost,
            TotalAmount = SubTotal + ShippingCost,
            Status = OrderStatus.Pending,
            PaymentMethod = "Cash on Delivery",
            Notes = Input.Notes
        };

        // Add order items (snapshot prices)
        foreach (var item in CartItems)
        {
            order.Items.Add(new OrderItem
            {
                ProductId = item.ProductId,
                UnitPrice = item.Price,
                Quantity = item.Quantity
            });
        }

        _db.Orders.Add(order);

        // Decrement stock
        var productIds = CartItems.Select(c => c.ProductId).ToList();
        var products = await _db.Products.Where(p => productIds.Contains(p.Id)).ToListAsync();
        foreach (var p in products)
        {
            var cartItem = CartItems.FirstOrDefault(c => c.ProductId == p.Id);
            if (cartItem is not null)
                p.StockQuantity = Math.Max(0, p.StockQuantity - cartItem.Quantity);
        }

        await _db.SaveChangesAsync();

        // Clear cart
        HttpContext.Session.Remove("cart");

        return RedirectToPage("/Checkout/Confirmation", new { orderId = order.Id });
    }

    // AJAX endpoint to get shipping cost when governorate changes
    public async Task<IActionResult> OnGetShippingAsync(string governorate, decimal subtotal)
    {
        var rate = await _shipping.CalculateShippingAsync(governorate, subtotal);
        return new JsonResult(new { rate });
    }

    private async Task LoadAsync()
    {
        var cartJson = HttpContext.Session.GetString("cart") ?? "{}";
        var cart = JsonSerializer.Deserialize<Dictionary<string, int>>(cartJson) ?? new();

        if (cart.Any())
        {
            var ids = cart.Keys.Select(int.Parse).ToList();
            var products = await _db.Products.AsNoTracking()
                .Where(p => ids.Contains(p.Id) && p.IsActive)
                .ToListAsync();

            foreach (var p in products)
            {
                var qty = cart.TryGetValue(p.Id.ToString(), out var q) ? q : 1;
                CartItems.Add(new CartSummaryItem
                {
                    ProductId = p.Id,
                    Name = p.Name,
                    Price = p.Price,
                    Quantity = qty,
                    ImagePath = p.ImagePath
                });
            }

            SubTotal = CartItems.Sum(c => c.LineTotal);
        }

        ShippingRates = await _shipping.GetAllRatesAsync();
    }
}
