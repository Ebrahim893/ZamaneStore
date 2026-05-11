using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Admin.Deals;

[Authorize]
public class CreateModel : PageModel
{
    private readonly AppDbContext _db;
    public CreateModel(AppDbContext db) => _db = db;

    [BindProperty] public DealInput Input { get; set; } = new();

    public List<Product> Products { get; private set; } = new();
    public List<Category> Categories { get; private set; } = new();

    public async Task OnGetAsync()
    {
        Products = await _db.Products.AsNoTracking()
                        .Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync();
        Categories = await _db.Categories.AsNoTracking()
                        .OrderBy(c => c.Name).ToListAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            Products = await _db.Products.AsNoTracking()
                            .Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync();
            Categories = await _db.Categories.AsNoTracking()
                            .OrderBy(c => c.Name).ToListAsync();
            return Page();
        }

        var deal = new Deal
        {
            Name = Input.Name.Trim(),
            BuyQuantity = Input.BuyQuantity,
            GetQuantity = Input.GetQuantity,
            IsActive = true,
            StartsAt = Input.StartsAt,
            ExpiresAt = Input.ExpiresAt,
            CreatedAt = DateTime.UtcNow
        };

        // بناء الـ Scopes
        if (Input.ScopeType == "All")
        {
            deal.Scopes.Add(new DealScope { ScopeType = DealScopeType.All });
        }
        else if (Input.ScopeType == "Product" && Input.SelectedProductIds?.Any() == true)
        {
            foreach (var pid in Input.SelectedProductIds)
                deal.Scopes.Add(new DealScope { ScopeType = DealScopeType.Product, ProductId = pid });
        }
        else if (Input.ScopeType == "Category" && Input.SelectedCategoryIds?.Any() == true)
        {
            foreach (var cid in Input.SelectedCategoryIds)
                deal.Scopes.Add(new DealScope { ScopeType = DealScopeType.Category, CategoryId = cid });
        }

        _db.Deals.Add(deal);
        await _db.SaveChangesAsync();

        TempData["DealMsg"] = $"Deal '{deal.Name}' created successfully!";
        return RedirectToPage("Index");
    }
}

public class DealInput
{
    [Required]
    [MaxLength(100)]
    [Display(Name = "Deal Name")]
    public string Name { get; set; } = string.Empty;

    [Required]
    [Range(1, 100)]
    [Display(Name = "Buy Quantity")]
    public int BuyQuantity { get; set; } = 1;

    [Required]
    [Range(1, 100)]
    [Display(Name = "Get Quantity (Free)")]
    public int GetQuantity { get; set; } = 1;

    [Display(Name = "Applies To")]
    public string ScopeType { get; set; } = "All"; // All / Product / Category

    public List<int>? SelectedProductIds { get; set; }
    public List<int>? SelectedCategoryIds { get; set; }

    [Display(Name = "Starts At")]
    public DateTime? StartsAt { get; set; }

    [Display(Name = "Expires At")]
    public DateTime? ExpiresAt { get; set; }
}