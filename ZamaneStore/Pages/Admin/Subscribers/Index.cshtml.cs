using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;

namespace ZamaneStore.Pages.Admin.Subscribers;

[Authorize]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<ZamaneStore.Modules.Subscribers.Models.Subscriber> Subscribers { get; set; } = new();

    public async Task OnGetAsync()
    {
        Subscribers = await _db.Subscribers
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var sub = await _db.Subscribers.FindAsync(id);
        if (sub is not null)
        {
            _db.Subscribers.Remove(sub);
            await _db.SaveChangesAsync();
        }
        return RedirectToPage();
    }
}