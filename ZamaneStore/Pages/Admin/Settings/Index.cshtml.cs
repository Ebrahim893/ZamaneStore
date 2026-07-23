using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Settings.Models;

namespace ZamaneStore.Pages.Admin.Settings;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public string PrivacyPolicy { get; private set; } = string.Empty;
    public string ReturnPolicy { get; private set; } = string.Empty;
    public string ShippingPolicy { get; private set; } = string.Empty;
    public string ContactInfo { get; private set; } = string.Empty;
    public string MarqueeText { get; private set; } = string.Empty;

    public bool Saved { get; private set; }

    public async Task OnGetAsync()
    {
        var settings = await _db.StoreSettings.ToListAsync();
        PrivacyPolicy = settings.FirstOrDefault(s => s.Key == "PrivacyPolicy")?.Value ?? string.Empty;
        ReturnPolicy = settings.FirstOrDefault(s => s.Key == "ReturnPolicy")?.Value ?? string.Empty;
        ShippingPolicy = settings.FirstOrDefault(s => s.Key == "ShippingPolicy")?.Value ?? string.Empty;
        ContactInfo = settings.FirstOrDefault(s => s.Key == "ContactInfo")?.Value ?? string.Empty;
        MarqueeText = settings.FirstOrDefault(s => s.Key == "MarqueeText")?.Value ?? string.Empty;
    }

    public async Task<IActionResult> OnPostAsync(
        string PrivacyPolicy,
        string ReturnPolicy,
        string ShippingPolicy,
        string ContactInfo,
        string MarqueeText)
    {
        var settings = await _db.StoreSettings.ToListAsync();

        await UpsertAsync(settings, "PrivacyPolicy", PrivacyPolicy);
        await UpsertAsync(settings, "ReturnPolicy", ReturnPolicy);
        await UpsertAsync(settings, "ShippingPolicy", ShippingPolicy);
        await UpsertAsync(settings, "ContactInfo", ContactInfo);
        await UpsertAsync(settings, "MarqueeText", MarqueeText);


        await _db.SaveChangesAsync();

        this.PrivacyPolicy = PrivacyPolicy;
        this.ReturnPolicy = ReturnPolicy;
        this.ShippingPolicy = ShippingPolicy;
        this.ContactInfo = ContactInfo;
        this.MarqueeText = MarqueeText;

        Saved = true;

        return Page();
    }

    private async Task UpsertAsync(
        List<StoreSetting> existing, string key, string value)
    {
        var row = existing.FirstOrDefault(s => s.Key == key);
        if (row is null)
        {
            _db.StoreSettings.Add(new StoreSetting
            {
                Key = key,
                Value = value ?? string.Empty,
                UpdatedAt = DateTime.UtcNow
            });
        }
        else
        {
            row.Value = value ?? string.Empty;
            row.UpdatedAt = DateTime.UtcNow;
        }
        await Task.CompletedTask;
    }
}