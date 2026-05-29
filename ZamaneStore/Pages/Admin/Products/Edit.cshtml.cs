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
    using ZamaneStore.Services;

namespace ZamaneStore.Pages.Admin.Products;

    [Authorize]
    public class EditModel : PageModel
    {
        private readonly AppDbContext _db;
        private readonly IImageService _images;
        private readonly EmailService _email;


    public EditModel(AppDbContext db, IImageService images, EmailService email)
    {
        _db = db;
        _images = images;
        _email = email;
    }

    [BindProperty] public ProductInput Input { get; set; } = new();
        public bool IsEdit { get; private set; }
        public string? ExistingImagePath { get; private set; }

        /// <summary>الصور الإضافية الموجودة مسبقاً — للعرض في صفحة التعديل</summary>
        public List<ProductImage> ExistingImages { get; private set; } = new();

        public List<SelectListItem> Categories { get; set; } = new();

        // ── Helper ────────────────────────────────────────────────────────────
        private async Task LoadCategoriesAsync()
        {
            Categories = await _db.Categories
                .OrderBy(c => c.Name)
                .Select(c => new SelectListItem { Value = c.Id.ToString(), Text = c.Name })
                .ToListAsync();
        }

        private async Task LoadExistingImagesAsync(int productId)
        {
            ExistingImages = await _db.ProductImages
                .Where(pi => pi.ProductId == productId)
                .OrderBy(pi => pi.SortOrder)
                .ToListAsync();
        }

        // ── GET ───────────────────────────────────────────────────────────────
        public async Task<IActionResult> OnGetAsync(int? id)
        {
            await LoadCategoriesAsync();

            if (id is null)
            {
                IsEdit = false;
                return Page();
            }

            var product = await _db.Products.FindAsync(id.Value);
            if (product is null) return NotFound();

            IsEdit = true;
            ExistingImagePath = product.ImagePath;
            await LoadExistingImagesAsync(id.Value);

            Input = new ProductInput
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                Price = product.Price,
                StockQuantity = product.StockQuantity,
                IsActive = product.IsActive,
                CategoryId = product.CategoryId
            };

            return Page();
        }

        // ── POST ──────────────────────────────────────────────────────────────
        public async Task<IActionResult> OnPostAsync()
        {
            ModelState.Remove(nameof(Input.ImageFile));
            ModelState.Remove(nameof(Input.AdditionalImages));

            if (!ModelState.IsValid)
            {
                await LoadCategoriesAsync();
                if (Input.Id != 0) await LoadExistingImagesAsync(Input.Id);
                return Page();
            }

            return Input.Id == 0
                ? await CreateAsync()
                : await UpdateAsync();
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
                CategoryId = Input.CategoryId,
                CreatedAt = DateTime.UtcNow
            };

            // ── الصورة الرئيسية ──────────────────────────────────────────────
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
            await _db.SaveChangesAsync(); // محتاج Id الأول عشان نربط الصور

            // ── الصور الإضافية ───────────────────────────────────────────────
            await SaveAdditionalImagesAsync(product.Id, startSortOrder: 0);

        // ── بعت إيميل للمشتركين ─────────────────────────────────────────────
        var subscribers = await _db.Subscribers.Select(s => s.Email).ToListAsync();
        var productUrl = $"https://localhost:7208/Products/Detail/{product.Id}";
        var imageTag = !string.IsNullOrEmpty(product.ImagePath)
            ? $"<img src='https://localhost:7208{product.ImagePath}' style='width:100%;max-width:400px;border-radius:8px;margin:16px 0' />"
            : "";

        var subject = $"New Arrival: {product.Name} — Zamané";
        var body = $"""
    <div style="font-family:Georgia,serif;max-width:500px;margin:auto;color:#1a1510">
        <h2 style="font-size:28px;margin-bottom:4px">New Arrival</h2>
        <h3 style="font-size:22px;color:#8b6914;margin-top:0">{product.Name}</h3>
        {imageTag}
        <p style="font-size:18px;margin:8px 0">
            <strong>EGP {product.Price:F2}</strong>
        </p>
        <a href="{productUrl}"
           style="display:inline-block;margin-top:16px;padding:12px 32px;
                  background:#1a1510;color:#fff;text-decoration:none;
                  border-radius:4px;font-size:15px;letter-spacing:1px">
            Shop Now
        </a>
        <p style="margin-top:32px;font-size:12px;color:#999">
            You're receiving this because you subscribed to Zamané updates.
        </p>
    </div>
""";

        foreach (var email in subscribers)
        {
            try { await _email.SendAsync(email, subject, body); }
            catch { }
        }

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
            product.CategoryId = Input.CategoryId;
            product.UpdatedAt = DateTime.UtcNow;

            // ── الصورة الرئيسية ──────────────────────────────────────────────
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
                    await LoadExistingImagesAsync(product.Id);
                    return Page();
                }
            }

            // ── حذف الصور المحددة للحذف ──────────────────────────────────────
            if (Input.DeleteImageIds.Any())
            {
                var toDelete = await _db.ProductImages
                    .Where(pi => Input.DeleteImageIds.Contains(pi.Id) && pi.ProductId == product.Id)
                    .ToListAsync();

                foreach (var img in toDelete)
                {
                    await _images.DeleteImageAsync(img.ImagePath);
                    _db.ProductImages.Remove(img);
                }
            }

            await _db.SaveChangesAsync();

            // ── الصور الإضافية الجديدة ────────────────────────────────────────
            // نحسب أعلى SortOrder موجود عشان نكمل منه
            var maxSort = await _db.ProductImages
                .Where(pi => pi.ProductId == product.Id)
                .MaxAsync(pi => (int?)pi.SortOrder) ?? -1;

            await SaveAdditionalImagesAsync(product.Id, startSortOrder: maxSort + 1);

            TempData["AdminMsg"] = $"Product '{product.Name}' updated successfully.";
            return RedirectToPage("/Admin/Products/Index");
        }

        // ── Shared helper: رفع الصور الإضافية وحفظها ─────────────────────────
        private async Task SaveAdditionalImagesAsync(int productId, int startSortOrder)
        {
            if (Input.AdditionalImages is not { Count: > 0 }) return;

            int sort = startSortOrder;
            foreach (var file in Input.AdditionalImages.Where(f => f is { Length: > 0 }))
            {
                try
                {
                    var path = await _images.SaveProductImageAsync(file);
                    _db.ProductImages.Add(new ProductImage
                    {
                        ProductId = productId,
                        ImagePath = path,
                        SortOrder = sort++,
                        CreatedAt = DateTime.UtcNow
                    });
                }
                catch
                {
                    // لو صورة واحدة فشلت، نكمل الباقي ولا نوقف العملية كلها
                }
            }

            await _db.SaveChangesAsync();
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
        public int CategoryId { get; set; }

        public bool IsActive { get; set; } = true;

        [Display(Name = "Main Product Image")]
        public IFormFile? ImageFile { get; set; }

        /// <summary>صور إضافية تُختار من الفورم (multiple)</summary>
        [Display(Name = "Additional Images")]
        public List<IFormFile>? AdditionalImages { get; set; }

        /// <summary>IDs الصور الإضافية المطلوب حذفها (checkboxes في الفورم)</summary>
        public List<int> DeleteImageIds { get; set; } = new();
    }