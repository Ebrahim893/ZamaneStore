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
public class EditModel : PageModel
{
    private readonly AppDbContext _db;
    public EditModel(AppDbContext db) => _db = db;

    [BindProperty] public DealInput Input { get; set; } = new();
    [BindProperty] public int DealId { get; set; }

    public List<Product> Products { get; private set; } = new();
    public List<Category> Categories { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var deal = await _db.Deals
            .Include(d => d.Scopes)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (deal == null) return NotFound();

        DealId = deal.Id;

        // نملأ الـ Input من الـ Deal الموجودة
        Input = new DealInput
        {
            Name = deal.Name,
            BuyQuantity = deal.BuyQuantity,
            GetQuantity = deal.GetQuantity,
            StartsAt = deal.StartsAt,
            ExpiresAt = deal.ExpiresAt,
        };

        // تحديد نوع الـ Scope
        if (deal.Scopes.Any(s => s.ScopeType == DealScopeType.All))
        {
            Input.ScopeType = "All";
        }
        else if (deal.Scopes.Any(s => s.ScopeType == DealScopeType.Category))
        {
            Input.ScopeType = "Category";
            Input.SelectedCategoryIds = deal.Scopes
                .Where(s => s.ScopeType == DealScopeType.Category && s.CategoryId.HasValue)
                .Select(s => s.CategoryId!.Value)
                .ToList();
        }
        else if (deal.Scopes.Any(s => s.ScopeType == DealScopeType.Product))
        {
            Input.ScopeType = "Product";
            Input.SelectedProductIds = deal.Scopes
                .Where(s => s.ScopeType == DealScopeType.Product && s.ProductId.HasValue)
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

        var deal = await _db.Deals
            .Include(d => d.Scopes)
            .FirstOrDefaultAsync(d => d.Id == DealId);

        if (deal == null) return NotFound();

        // تحديث البيانات
        deal.Name = Input.Name.Trim();
        deal.BuyQuantity = Input.BuyQuantity;
        deal.GetQuantity = Input.GetQuantity;
        deal.StartsAt = Input.StartsAt;
        deal.ExpiresAt = Input.ExpiresAt;

        // حذف الـ Scopes القديمة وإضافة الجديدة
        _db.DealScopes.RemoveRange(deal.Scopes);

        if (Input.ScopeType == "All")
        {
            deal.Scopes = new List<DealScope>
            {
                new DealScope { ScopeType = DealScopeType.All }
            };
        }
        else if (Input.ScopeType == "Product" && Input.SelectedProductIds?.Any() == true)
        {
            deal.Scopes = Input.SelectedProductIds
                .Select(pid => new DealScope { ScopeType = DealScopeType.Product, ProductId = pid })
                .ToList();
        }
        else if (Input.ScopeType == "Category" && Input.SelectedCategoryIds?.Any() == true)
        {
            deal.Scopes = Input.SelectedCategoryIds
                .Select(cid => new DealScope { ScopeType = DealScopeType.Category, CategoryId = cid })
                .ToList();
        }

        await _db.SaveChangesAsync();

        TempData["DealMsg"] = $"Deal '{deal.Name}' updated successfully!";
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