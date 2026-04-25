using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Services;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Admin.Products;

[Authorize]
public class EditModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IImageService _images;

    public EditModel(AppDbContext db, IImageService images)
    {
        _db = db;
        _images = images;
    }

    [BindProperty] public ProductInput Input { get; set; } = new();
    public bool IsEdit { get; private set; }
    public string? ExistingImagePath { get; private set; }

    // قائمة التصنيفات للعرض في الـ Dropdown
    public List<SelectListItem> Categories { get; set; } = new();

    // ── Helper to load categories ─────────────────────────────────────────
    private async Task LoadCategoriesAsync()
    {
        Categories = await _db.Categories
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem { Value = c.Id.ToString(), Text = c.Name })
            .ToListAsync();
    }

    // ── GET ───────────────────────────────────────────────────────────────
    public async Task<IActionResult> OnGetAsync(int? id)
    {
        await LoadCategoriesAsync(); // تحميل القائمة

        if (id is null)
        {
            IsEdit = false;
            return Page();
        }

        var product = await _db.Products.FindAsync(id.Value);
        if (product is null) return NotFound();

        IsEdit = true;
        ExistingImagePath = product.ImagePath;
        Input = new ProductInput
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            IsActive = product.IsActive,
            CategoryId = product.CategoryId // جلب التصنيف الحالي
        };

        return Page();
    }

    // ── POST ──────────────────────────────────────────────────────────────
    public async Task<IActionResult> OnPostAsync()
    {
        ModelState.Remove(nameof(Input.ImageFile));

        if (!ModelState.IsValid)
        {
            await LoadCategoriesAsync(); // إعادة تحميل القائمة في حالة فشل الـ Validation
            return Page();
        }

        if (Input.Id == 0)
            return await CreateAsync();
        else
            return await UpdateAsync();
    }

    // ─────────────────────────────────────────────────────────────────────
    private async Task<IActionResult> CreateAsync()
    {
        var product = new Product
        {
            Name = Input.Name.Trim(),
            Description = Input.Description?.Trim(),
            Price = Input.Price,
            StockQuantity = Input.StockQuantity,
            IsActive = Input.IsActive,
            CategoryId = Input.CategoryId, // حفظ التصنيف
            CreatedAt = DateTime.UtcNow
        };

        if (Input.ImageFile is { Length: > 0 })
        {
            try
            {
                product.ImagePath = await _images.SaveProductImageAsync(Input.ImageFile);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(nameof(Input.ImageFile), ex.Message);
                await LoadCategoriesAsync();
                return Page();
            }
        }

        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        TempData["AdminMsg"] = $"Product '{product.Name}' created successfully.";
        return RedirectToPage("/Admin/Products/Index");
    }

    // ─────────────────────────────────────────────────────────────────────
    private async Task<IActionResult> UpdateAsync()
    {
        var product = await _db.Products.FindAsync(Input.Id);
        if (product is null) return NotFound();

        product.Name = Input.Name.Trim();
        product.Description = Input.Description?.Trim();
        product.Price = Input.Price;
        product.StockQuantity = Input.StockQuantity;
        product.IsActive = Input.IsActive;
        product.CategoryId = Input.CategoryId; // تحديث التصنيف
        product.UpdatedAt = DateTime.UtcNow;

        if (Input.ImageFile is { Length: > 0 })
        {
            try
            {
                if (!string.IsNullOrEmpty(product.ImagePath))
                    await _images.DeleteImageAsync(product.ImagePath);

                product.ImagePath = await _images.SaveProductImageAsync(Input.ImageFile);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(nameof(Input.ImageFile), ex.Message);
                ExistingImagePath = product.ImagePath;
                IsEdit = true;
                await LoadCategoriesAsync();
                return Page();
            }
        }

        await _db.SaveChangesAsync();

        TempData["AdminMsg"] = $"Product '{product.Name}' updated successfully.";
        return RedirectToPage("/Admin/Products/Index");
    }
}

// ── Strongly-typed form ───────────────────────────────────────────────────
public class ProductInput
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Product name is required.")]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Price is required.")]
    [Range(0.01, 999999.99, ErrorMessage = "Price must be greater than zero.")]
    [Column(TypeName = "decimal(18,2)")]
    public decimal Price { get; set; }

    [Range(0, 100000, ErrorMessage = "Stock must be between 0 and 100,000.")]
    [Display(Name = "Stock Quantity")]
    public int StockQuantity { get; set; }

    [Display(Name = "Category")]
    [Required(ErrorMessage = "Please select a category.")]
    public int CategoryId { get; set; } // حقل التصنيف

    public bool IsActive { get; set; } = true;

    [Display(Name = "Product Image")]
    public IFormFile? ImageFile { get; set; }
}