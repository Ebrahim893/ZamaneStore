using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Pages.Products;

public class DetailModel : PageModel
{
    private readonly AppDbContext _db;
    public DetailModel(AppDbContext db) => _db = db;

    public Product Product { get; private set; } = null!;

    [BindProperty]
    public int Quantity { get; set; } = 1;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var product = await _db.Products.FindAsync(id);

        if (product is null || !product.IsActive)
            return NotFound();

        Product = product;
        return Page();
    }

    public async Task<IActionResult> OnPostAddToCartAsync(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product is null || !product.IsActive)
            return NotFound();

        if (Quantity < 1) Quantity = 1;
        if (Quantity > product.StockQuantity) Quantity = product.StockQuantity;

        CartSessionHelper.AddOrUpdate(HttpContext.Session, new CartItem
        {
            ProductId = product.Id,
            Name = product.Name,
            Price = product.Price,
            Quantity = Quantity,
            ImagePath = product.ImagePath
        });

        TempData["CartMessage"] = $"'{product.Name}' added to cart.";
        return RedirectToPage("/Cart/Index");
    }
}
