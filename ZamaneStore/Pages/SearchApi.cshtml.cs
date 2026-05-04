using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;

namespace ZamaneStore.Pages;

public class SearchApiModel : PageModel
{
    private readonly AppDbContext _db;
    public SearchApiModel(AppDbContext db) => _db = db;

    public async Task<IActionResult> OnGetAsync(string q)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Length < 2)
            return new JsonResult(new List<object>());

        var results = await _db.Products
            .AsNoTracking()
            .Where(p => p.IsActive &&
                        (p.Name.Contains(q) || (p.Description != null && p.Description.Contains(q))))
            .Take(8)
            .Select(p => new {
                p.Id,
                p.Name,
                p.Price,
                Image = p.ImagePath ?? "/images/no-image.webp"
            })
            .ToListAsync();

        return new JsonResult(results);
    }
}