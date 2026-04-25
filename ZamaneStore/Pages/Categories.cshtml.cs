using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages;

public class CategoriesModel : PageModel
{
    private readonly AppDbContext _db;
    public CategoriesModel(AppDbContext db) => _db = db;

    public List<Category> Categories { get; set; } = new();

    public async Task OnGetAsync()
    {
        // بنجيب كل الكاتيجوريز عشان نعرضهم
        Categories = await _db.Categories.ToListAsync();
    }
}