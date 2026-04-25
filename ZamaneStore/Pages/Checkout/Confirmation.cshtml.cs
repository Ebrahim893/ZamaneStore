using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Checkout;

public class ConfirmationModel : PageModel
{
    private readonly AppDbContext _db;
    public ConfirmationModel(AppDbContext db) => _db = db;

    public Order Order { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(int orderId)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Items)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order is null)
            return NotFound();

        Order = order;
        return Page();
    }
}
