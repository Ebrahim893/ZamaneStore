using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Services;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Admin.Products;


public class EditModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IImageService _imageService;

    public EditModel(AppDbContext db, IImageService imageService)
    {
        _db = db;
        _imageService = imageService;
    }

    [BindProperty]
    public ProductInputModel Input { get; set; } = new();

    public bool IsNew => Input.Id == 0;
    public string? ExistingImagePath { get; private set; }

    public async Task<IActionResult> OnGetAsync(int? id)
    {
        if (id.HasValue)
        {
            var product = await _db.Products.FindAsync(id.Value);
            if (product is null) return NotFound();

            Input = new ProductInputModel
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                Price = product.Price,
                StockQuantity = product.StockQuantity,
                IsActive = product.IsActive
            };
            ExistingImagePath = product.ImagePath;
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        if (Input.Id == 0)
        {
            // Create new product
            var product = new Product
            {
                Name = Input.Name,
                Description = Input.Description,
                Price = Input.Price,
                StockQuantity = Input.StockQuantity,
                IsActive = Input.IsActive
            };

            if (Input.Image is not null && Input.Image.Length > 0)
                product.ImagePath = await _imageService.SaveProductImageAsync(Input.Image);

            _db.Products.Add(product);
            await _db.SaveChangesAsync();

            // تم تصحيح السطر أدناه
            TempData["Success"] = $"{product.Name} created successfully!";
        }
        else
        {
            // Update existing
            var product = await _db.Products.FindAsync(Input.Id);
            if (product is null) return NotFound();

            product.Name = Input.Name;
            product.Description = Input.Description;
            product.Price = Input.Price;
            product.StockQuantity = Input.StockQuantity;
            product.IsActive = Input.IsActive;

            if (Input.Image is not null && Input.Image.Length > 0)
            {
                // Delete old image
                if (!string.IsNullOrEmpty(product.ImagePath))
                    await _imageService.DeleteImageAsync(product.ImagePath);

                product.ImagePath = await _imageService.SaveProductImageAsync(Input.Image);
            }

            await _db.SaveChangesAsync();

            // تم تصحيح السطر أدناه
            TempData["Success"] = $"{product.Name} updated successfully!";
        }

        return RedirectToPage("/Admin/Products/Index");
    }
}

public class ProductInputModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Product name is required")]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    [Required, Range(0.01, 999999.99, ErrorMessage = "Price must be greater than 0")]
    public decimal Price { get; set; }

    [Required, Range(0, 99999)]
    public int StockQuantity { get; set; }

    public bool IsActive { get; set; } = true;

    public IFormFile? Image { get; set; }
}