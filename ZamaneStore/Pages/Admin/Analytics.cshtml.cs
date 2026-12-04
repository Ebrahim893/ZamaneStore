using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;

namespace ZamaneStore.Pages.Admin;

[Authorize]
public class AnalyticsModel : PageModel
{
    private readonly AppDbContext _db;
    public AnalyticsModel(AppDbContext db) => _db = db;

    public Dictionary<int, string> ProductNames { get; set; } = new();
    public Dictionary<int, string> CategoryNames { get; set; } = new();

    public async Task OnGetAsync()
    {
        ProductNames = await _db.Products.ToDictionaryAsync(p => p.Id, p => p.Name);
        CategoryNames = await _db.Categories.ToDictionaryAsync(c => c.Id, c => c.Name);
    }
}