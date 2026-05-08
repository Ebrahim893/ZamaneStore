using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Modules.Catalog.Models;

/// <summary>
/// Represents a product listed in the store catalog.
/// Images are stored as compressed WebP files via ImageService.
/// </summary>
public class Product
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Product name is required.")]
    [MaxLength(200, ErrorMessage = "Name cannot exceed 200 characters.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000, ErrorMessage = "Description cannot exceed 2000 characters.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Price is required.")]
    [Column(TypeName = "decimal(18,2)")]
    [Range(0.01, 999999.99, ErrorMessage = "Price must be greater than zero.")]
    public decimal Price { get; set; }

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Stock quantity cannot be negative.")]
    public int StockQuantity { get; set; }

    /// <summary>
    /// Relative path to the primary/main compressed WebP image,
    /// e.g. /uploads/products/abc123.webp
    /// Null when no image has been uploaded yet.
    /// </summary>
    public string? ImagePath { get; set; }

    /// <summary>
    /// Controls visibility on the storefront. Soft-delete pattern —
    /// set to false instead of physically deleting to preserve order history.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    /// <summary>
    /// Extra gallery images (beyond the main ImagePath).
    /// Ordered by SortOrder ascending.
    /// </summary>
    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
}