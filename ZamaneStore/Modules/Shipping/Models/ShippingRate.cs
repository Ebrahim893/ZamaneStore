using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZamaneStore.Modules.Shipping.Models;

/// <summary>
/// Stores the flat shipping rate for each Egyptian governorate.
/// Seeded via AppDbContext.OnModelCreating — all 27 governorates
/// are pre-populated on first EnsureCreated() call.
/// </summary>
public class ShippingRate
{
    public int Id { get; set; }

    /// <summary>
    /// Exact governorate name used for lookup from the checkout form.
    /// Unique index is enforced in AppDbContext — one rate per governorate.
    /// </summary>
    [Required(ErrorMessage = "Governorate is required.")]
    [MaxLength(100)]
    public string Governorate { get; set; } = string.Empty;

    /// <summary>Flat shipping fee in Egyptian Pounds (EGP).</summary>
    [Column(TypeName = "decimal(18,2)")]
    [Range(0, 9999.99, ErrorMessage = "Rate must be a non-negative value.")]
    public decimal Rate { get; set; }

    /// <summary>
    /// When the order subtotal reaches or exceeds this value, shipping is free.
    /// Set to 0 to disable free shipping for this governorate.
    /// Example: Cairo = 500 → orders above EGP 500 ship for free.
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal FreeShippingAbove { get; set; } = 0;
}