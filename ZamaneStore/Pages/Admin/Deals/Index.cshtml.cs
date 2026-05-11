using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Admin.Deals;

[Authorize]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<Deal> Deals { get; private set; } = new();
    public string? Message { get; private set; }

    public async Task OnGetAsync()
    {
        Deals = await _db.Deals
            .AsNoTracking()
            .Include(d => d.Scopes)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync();

        Message = TempData["DealMsg"] as string;
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var deal = await _db.Deals.FindAsync(id);
        if (deal == null) return NotFound();

        deal.IsActive = !deal.IsActive;
        await _db.SaveChangesAsync();

        TempData["DealMsg"] = $"Deal '{deal.Name}' {(deal.IsActive ? "activated" : "deactivated")}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var deal = await _db.Deals.FindAsync(id);
        if (deal == null) return NotFound();

        _db.Deals.Remove(deal);
        await _db.SaveChangesAsync();

        TempData["DealMsg"] = $"Deal '{deal.Name}' deleted.";
        return RedirectToPage();
    }
}