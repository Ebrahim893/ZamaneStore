using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Admin.Orders;

[Authorize]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<Order> Orders { get; private set; } = new();
    public string? FilterStatus { get; private set; }
    public string? FilterPhone { get; private set; }
    public string? Message { get; private set; }

    public async Task OnGetAsync(string? status, string? phone)
    {
        FilterStatus = status;
        FilterPhone = phone;

        var query = _db.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Items)
                .ThenInclude(i => i.Product)
            .OrderByDescending(o => o.CreatedAt)
            .AsQueryable();

        if (!string.IsNullOrEmpty(status) &&
            Enum.TryParse<OrderStatus>(status, out var parsed))
        {
            query = query.Where(o => o.Status == parsed);
        }

        if (!string.IsNullOrEmpty(phone))
        {
            query = query.Where(o => o.Customer.WhatsApp == phone);
        }

        Orders = await query.Take(200).ToListAsync();
        Message = TempData["AdminMsg"] as string;
    }

    public async Task<IActionResult> OnPostUpdateStatusAsync(int orderId, string newStatus)
    {
        if (!Enum.TryParse<OrderStatus>(newStatus, out var status))
            return BadRequest();

        var order = await _db.Orders
            .Include(o => o.Items)
            .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null) return NotFound();

        bool IsActiveStatus(OrderStatus s) =>
            s == OrderStatus.Confirmed || s == OrderStatus.Shipped || s == OrderStatus.Delivered;

        bool wasActive = IsActiveStatus(order.Status);
        bool isActive = IsActiveStatus(status);

        if (!wasActive && isActive)
        {
            foreach (var item in order.Items)
            {
                if (item.Product != null)
                    item.Product.StockQuantity -= item.Quantity;
            }
        }
        else if (wasActive && !isActive)
        {
            foreach (var item in order.Items)
            {
                if (item.Product != null)
                    item.Product.StockQuantity += item.Quantity;
            }
        }

        order.Status = status;
        order.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["AdminMsg"] = $"Order #{orderId} updated to '{status}'.";
        return RedirectToPage(new { status = FilterStatus, phone = FilterPhone });
    }
}