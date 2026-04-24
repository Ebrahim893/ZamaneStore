using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Admin.Orders;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)]
    public string? Status { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    public List<Order> Orders { get; private set; } = new();

    public int PendingCount { get; private set; }
    public int ConfirmedCount { get; private set; }
    public int ShippedCount { get; private set; }
    public int DeliveredCount { get; private set; }

    public async Task OnGetAsync()
    {
        var query = _db.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Items)
            .AsQueryable();

        if (!string.IsNullOrEmpty(Status) && Enum.TryParse<OrderStatus>(Status, out var statusEnum))
            query = query.Where(o => o.Status == statusEnum);

        if (!string.IsNullOrWhiteSpace(Search))
            query = query.Where(o =>
                o.Customer.FullName.Contains(Search) ||
                o.Customer.WhatsApp.Contains(Search) ||
                o.Id.ToString() == Search);

        Orders = await query.OrderByDescending(o => o.CreatedAt).ToListAsync();

        // Counts for tabs
        PendingCount = await _db.Orders.CountAsync(o => o.Status == OrderStatus.Pending);
        ConfirmedCount = await _db.Orders.CountAsync(o => o.Status == OrderStatus.Confirmed);
        ShippedCount = await _db.Orders.CountAsync(o => o.Status == OrderStatus.Shipped);
        DeliveredCount = await _db.Orders.CountAsync(o => o.Status == OrderStatus.Delivered);
    }

    public async Task<IActionResult> OnPostUpdateStatusAsync(int id, OrderStatus newStatus)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order is null) return NotFound();

        order.Status = newStatus;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Order #{id} status updated to {newStatus}.";
        return RedirectToPage(new { Status, Search });
    }
}
