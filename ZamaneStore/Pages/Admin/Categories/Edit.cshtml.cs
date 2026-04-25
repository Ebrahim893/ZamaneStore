using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Services;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Admin.Categories;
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

    [BindProperty] public Category Category { get; set; } = new();

    // للتعامل مع رفع الصورة
    [BindProperty] public IFormFile? ImageFile { get; set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        Category = await _db.Categories.FindAsync(id);
        if (Category == null) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var categoryInDb = await _db.Categories.FindAsync(Category.Id);
        if (categoryInDb == null) return NotFound();

        categoryInDb.Name = Category.Name;
        categoryInDb.Description = Category.Description;

        if (ImageFile != null && ImageFile.Length > 0)
        {
            // حذف القديمة لو موجودة
            if (!string.IsNullOrEmpty(categoryInDb.ImagePath))
                await _images.DeleteImageAsync(categoryInDb.ImagePath);

            // حفظ الجديدة
            categoryInDb.ImagePath = await _images.SaveProductImageAsync(ImageFile);
        }

        await _db.SaveChangesAsync();
        TempData["AdminMsg"] = "Category updated successfully.";
        return RedirectToPage("Index");
    }
}