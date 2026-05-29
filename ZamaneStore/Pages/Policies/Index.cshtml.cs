using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;

namespace ZamaneStore.Pages.Policies;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public string PrivacyPolicy { get; private set; } = string.Empty;
    public string ReturnPolicy { get; private set; } = string.Empty;
    public string ShippingPolicy { get; private set; } = string.Empty;
    public string ContactInfo { get; private set; } = string.Empty;

    public async Task OnGetAsync()
    {
        var settings = await _db.StoreSettings.ToListAsync();

        PrivacyPolicy = settings.FirstOrDefault(s => s.Key == "PrivacyPolicy")?.Value ?? string.Empty;
        ReturnPolicy = settings.FirstOrDefault(s => s.Key == "ReturnPolicy")?.Value ?? string.Empty;
        ShippingPolicy = settings.FirstOrDefault(s => s.Key == "ShippingPolicy")?.Value ?? string.Empty;
        ContactInfo = settings.FirstOrDefault(s => s.Key == "ContactInfo")?.Value ?? string.Empty;
    }
}