using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Modules.Catalog.Models;

public class Category
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    // Navigation property (علاقة عكسية)
    public string? ImagePath { get; set; }
    public ICollection<Product> Products { get; set; } = new List<Product>();
}