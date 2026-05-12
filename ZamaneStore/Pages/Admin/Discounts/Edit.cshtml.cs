using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Admin.Discounts;

[Authorize]
public class EditModel : PageModel
{
    private readonly AppDbContext _db;
    public EditModel(AppDbContext db) => _db = db;

    [BindProperty] public DiscountInput Input { get; set; } = new();
    [BindProperty] public int DiscountId { get; set; }

    public List<Product> Products { get; private set; } = new();
    public List<Category> Categories { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var discount = await _db.Discounts
            .Include(d => d.Scopes)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (discount == null) return NotFound();

        DiscountId = discount.Id;

        Input = new DiscountInput
        {
            Name = discount.Name,
            DiscountType = discount.DiscountType,
            DiscountValue = discount.DiscountValue,
            StartsAt = discount.StartsAt,
            ExpiresAt = discount.ExpiresAt,
        };

        if (discount.Scopes.Any(s => s.ScopeType == DiscountScopeType.Category))
        {
            Input.ScopeType = "Category";
            Input.SelectedCategoryIds = discount.Scopes
                .Where(s => s.ScopeType == DiscountScopeType.Category && s.CategoryId.HasValue)
                .Select(s => s.CategoryId!.Value)
                .ToList();
        }
        else
        {
            Input.ScopeType = "Product";
            Input.SelectedProductIds = discount.Scopes
                .Where(s => s.ScopeType == DiscountScopeType.Product && s.ProductId.HasValue)
                .Select(s => s.ProductId!.Value)
                .ToList();
        }

        await LoadListsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            await LoadListsAsync();
            return Page();
        }

        var discount = await _db.Discounts
            .Include(d => d.Scopes)
            .FirstOrDefaultAsync(d => d.Id == DiscountId);

        if (discount == null) return NotFound();

        discount.Name = Input.Name.Trim();
        discount.DiscountType = Input.DiscountType;
        discount.DiscountValue = Input.DiscountValue;
        discount.StartsAt = Input.StartsAt;
        discount.ExpiresAt = Input.ExpiresAt;

        _db.DiscountScopes.RemoveRange(discount.Scopes);

        if (Input.ScopeType == "Product" && Input.SelectedProductIds?.Any() == true)
        {
            discount.Scopes = Input.SelectedProductIds
                .Select(pid => new DiscountScope
                {
                    ScopeType = DiscountScopeType.Product,
                    ProductId = pid
                }).ToList();
        }
        else if (Input.ScopeType == "Category" && Input.SelectedCategoryIds?.Any() == true)
        {
            discount.Scopes = Input.SelectedCategoryIds
                .Select(cid => new DiscountScope
                {
                    ScopeType = DiscountScopeType.Category,
                    CategoryId = cid
                }).ToList();
        }

        await _db.SaveChangesAsync();

        TempData["DiscountMsg"] = $"Discount '{discount.Name}' updated!";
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