using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Admin.Discounts;

[Authorize]
public class CreateModel : PageModel
{
    private readonly AppDbContext _db;
    public CreateModel(AppDbContext db) => _db = db;

    [BindProperty] public DiscountInput Input { get; set; } = new();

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
            await LoadListsAsync();
            return Page();
        }

        var discount = new Discount
        {
            Name = Input.Name.Trim(),
            DiscountType = Input.DiscountType,
            DiscountValue = Input.DiscountValue,
            IsActive = true,
            StartsAt = Input.StartsAt,
            ExpiresAt = Input.ExpiresAt,
            CreatedAt = DateTime.UtcNow
        };

        if (Input.ScopeType == "Product" && Input.SelectedProductIds?.Any() == true)
        {
            foreach (var pid in Input.SelectedProductIds)
                discount.Scopes.Add(new DiscountScope
                {
                    ScopeType = DiscountScopeType.Product,
                    ProductId = pid
                });
        }
        else if (Input.ScopeType == "Category" && Input.SelectedCategoryIds?.Any() == true)
        {
            foreach (var cid in Input.SelectedCategoryIds)
                discount.Scopes.Add(new DiscountScope
                {
                    ScopeType = DiscountScopeType.Category,
                    CategoryId = cid
                });
        }

        _db.Discounts.Add(discount);
        await _db.SaveChangesAsync();

        TempData["DiscountMsg"] = $"Discount '{discount.Name}' created!";
        return RedirectToPage("Index");
    }

    private async Task LoadListsAsync()
    {
        Products = await _db.Products.AsNoTracking()
                        .Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync();
        Categories = await _db.Categories.AsNoTracking()
                        .OrderBy(c => c.Name).ToListAsync();
    }
}

public class DiscountInput
{
    [Required]
    [MaxLength(100)]
    [Display(Name = "Discount Name")]
    public string Name { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Discount Type")]
    public DiscountType DiscountType { get; set; }

    [Required]
    [Range(0.01, 100000)]
    [Display(Name = "Value")]
    public decimal DiscountValue { get; set; }

    [Display(Name = "Applies To")]
    public string ScopeType { get; set; } = "Product";

    public List<int>? SelectedProductIds { get; set; }
    public List<int>? SelectedCategoryIds { get; set; }

    [Display(Name = "Starts At")]
    public DateTime? StartsAt { get; set; }

    [Display(Name = "Expires At")]
    public DateTime? ExpiresAt { get; set; }
}