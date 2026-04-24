using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZamaneStore.Modules.Shipping.Models;

public class ShippingRate
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Governorate { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Rate { get; set; }

    // Optional: free shipping above this subtotal (0 = never free)
    [Column(TypeName = "decimal(18,2)")]
    public decimal FreeShippingAbove { get; set; } = 0;
}