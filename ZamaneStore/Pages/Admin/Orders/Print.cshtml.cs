using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Admin.Orders;

[Authorize]
public class PrintModel : PageModel
{
    private readonly AppDbContext _db;
    public PrintModel(AppDbContext db) => _db = db;

    public Order? Order { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        Order = await _db.Orders
            .Include(o => o.Customer)
            .Include(o => o.PromoCode)   // ← أضف السطر ده
            .Include(o => o.Items)
            .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (Order == null) return NotFound();

        return Page();
    }
}