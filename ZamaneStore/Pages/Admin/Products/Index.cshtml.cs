using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using ZamaneStore.Data;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Admin.Products;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool? ActiveOnly { get; set; }

    public List<Product> Products { get; private set; } = new();

    public async Task OnGetAsync()
    {
        var query = _db.Products.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(Search))
            query = query.Where(p => p.Name.Contains(Search));

        if (ActiveOnly == true)
            query = query.Where(p => p.IsActive);

        Products = await query.OrderByDescending(p => p.CreatedAt).ToListAsync();
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product is null) return NotFound();

        product.IsActive = !product.IsActive;
        await _db.SaveChangesAsync();

        // تم إصلاح النص هنا ليصبح في سطر واحد صحيح
        TempData["Success"] = $"{product.Name} is now {(product.IsActive ? "active" : "hidden")}.";

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product is null) return NotFound();

        // Soft-delete by deactivating (preserve order history)
        product.IsActive = false;
        await _db.SaveChangesAsync();

        // تم إصلاح النص هنا ليصبح في سطر واحد صحيح
        TempData["Success"] = $"{product.Name} has been removed from the store.";

        return RedirectToPage();
    }
}