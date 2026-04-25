using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Services; // تأكد من وجود هذا الـ Namespace
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Admin.Categories;
[Authorize]
public class CreateModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IImageService _images;

    public CreateModel(AppDbContext db, IImageService images)
    {
        _db = db;
        _images = images;
    }

    [BindProperty] public Category Category { get; set; } = new();
    [BindProperty] public IFormFile? ImageFile { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        // منطق رفع الصورة
        if (ImageFile is { Length: > 0 })
        {
            try
            {
                Category.ImagePath = await _images.SaveProductImageAsync(ImageFile);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(nameof(ImageFile), ex.Message);
                return Page();
            }
        }

        _db.Categories.Add(Category);
        await _db.SaveChangesAsync();

        TempData["AdminMsg"] = "Category created successfully.";
        return RedirectToPage("Index");
    }
}