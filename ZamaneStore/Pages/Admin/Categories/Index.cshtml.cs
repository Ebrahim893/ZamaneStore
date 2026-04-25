using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Admin.Categories;
[Authorize]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<Category> Categories { get; set; } = new();

    public async Task OnGetAsync()
    {
        Categories = await _db.Categories.ToListAsync();
    }
    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var category = await _db.Categories.FindAsync(id);

        if (category == null)
            return NotFound();

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync();

        // رسالة تأكيد اختياري لو عايز تظهرها
        TempData["AdminMsg"] = "Category deleted successfully.";

        return RedirectToPage();
    }
}
