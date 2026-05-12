using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Admin.Discounts;

[Authorize]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<Discount> Discounts { get; private set; } = new();
    public string? Message { get; private set; }

    public async Task OnGetAsync()
    {
        Discounts = await _db.Discounts
            .AsNoTracking()
            .Include(d => d.Scopes)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync();

        Message = TempData["DiscountMsg"] as string;
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var discount = await _db.Discounts.FindAsync(id);
        if (discount == null) return NotFound();

        discount.IsActive = !discount.IsActive;
        await _db.SaveChangesAsync();

        TempData["DiscountMsg"] = $"Discount '{discount.Name}' {(discount.IsActive ? "activated" : "deactivated")}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var discount = await _db.Discounts.FindAsync(id);
        if (discount == null) return NotFound();

        _db.Discounts.Remove(discount);
        await _db.SaveChangesAsync();

        TempData["DiscountMsg"] = $"Discount '{discount.Name}' deleted.";
        return RedirectToPage();
    }
}