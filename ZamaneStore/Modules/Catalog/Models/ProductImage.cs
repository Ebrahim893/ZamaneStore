using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Modules.Catalog.Models;

/// <summary>
/// Additional images for a product (beyond the main ImagePath on Product).
/// Stored as compressed WebP files via ImageService.
/// </summary>
public class ProductImage
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    /// <summary>
    /// Relative path to the WebP image, e.g. /uploads/products/abc123.webp
    /// </summary>
    public string ImagePath { get; set; } = string.Empty;

    /// <summary>
    /// Display order in the gallery — 0 = first thumbnail shown.
    /// </summary>
    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}