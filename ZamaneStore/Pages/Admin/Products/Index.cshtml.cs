using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Services;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Admin.Products;

[Authorize]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IImageService _images;

    public IndexModel(AppDbContext db, IImageService images)
    {
        _db = db;
        _images = images;
    }

    public List<Product> Products { get; private set; } = new();
    public string? Message { get; private set; }
    public bool IsError { get; private set; }

    public async Task OnGetAsync()
    {
        Products = await _db.Products
            .AsNoTracking()
            .Include(p => p.Category) // Include category for display
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        Message = TempData["AdminMsg"] as string;
        IsError = TempData["AdminErr"] as bool? ?? false;
    }

    // ── Toggle active/inactive ────────────────────────────────────────────
    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product is null) return NotFound();

        product.IsActive = !product.IsActive;
        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["AdminMsg"] = $"'{product.Name}' is now {(product.IsActive ? "active" : "hidden")}.";
        return RedirectToPage();
    }

    // ── Delete ────────────────────────────────────────────────────────────
    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product is null) return NotFound();

        // Check for existing orders — use soft-delete if linked
        var hasOrders = await _db.OrderItems.AnyAsync(oi => oi.ProductId == id);
        if (hasOrders)
        {
            product.IsActive = false;
            product.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["AdminMsg"] = $"'{product.Name}' hidden (has existing orders — not deleted).";
            TempData["AdminErr"] = true;
        }
        else
        {
            if (!string.IsNullOrEmpty(product.ImagePath))
                await _images.DeleteImageAsync(product.ImagePath);

            _db.Products.Remove(product);
            await _db.SaveChangesAsync();
            TempData["AdminMsg"] = $"'{product.Name}' deleted successfully.";
        }

        return RedirectToPage();
    }
}