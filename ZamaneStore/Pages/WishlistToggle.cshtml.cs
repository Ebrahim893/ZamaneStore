using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Modules.Catalog.Services;

namespace ZamaneStore.Pages;

public class WishlistToggleModel : PageModel
{
    private readonly IProductService _products;

    public WishlistToggleModel(IProductService products)
    {
        _products = products;
    }

    // POST /WishlistToggle?productId=5
    // Returns JSON: { "added": true/false, "count": 3 }
    public async Task<IActionResult> OnPostAsync(int productId)
    {
        var product = await _products.GetByIdAsync(productId);
        if (product is null) return NotFound();

        var item = new WishlistItem
        {
            ProductId = product.Id,
            Name = product.Name,
            Price = product.Price,
            OriginalPrice = null,
            ImagePath = product.ImagePath,
            Slug = product.Id.ToString()
        };

        bool added = WishlistHelper.Toggle(HttpContext, item);
        int count = WishlistHelper.GetCount(HttpContext);

        return new JsonResult(new { added, count });
    }
}
