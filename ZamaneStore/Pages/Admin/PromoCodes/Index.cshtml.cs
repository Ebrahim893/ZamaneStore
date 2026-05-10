using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Admin.PromoCodes;

[Authorize]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<PromoCode> PromoCodes { get; private set; } = new();
    public string? Message { get; private set; }

    public async Task OnGetAsync()
    {
        PromoCodes = await _db.PromoCodes
            .AsNoTracking()
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        Message = TempData["PromoMsg"] as string;
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var promo = await _db.PromoCodes.FindAsync(id);
        if (promo == null) return NotFound();

        promo.IsActive = !promo.IsActive;
        await _db.SaveChangesAsync();

        TempData["PromoMsg"] = $"Promo code '{promo.Code}' has been {(promo.IsActive ? "activated" : "deactivated")}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var promo = await _db.PromoCodes.FindAsync(id);
        if (promo == null) return NotFound();

        _db.PromoCodes.Remove(promo);
        await _db.SaveChangesAsync();

        TempData["PromoMsg"] = $"Promo code '{promo.Code}' has been deleted.";
        return RedirectToPage();
    }
}