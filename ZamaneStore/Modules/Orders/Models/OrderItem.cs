using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Modules.Orders.Models;

/// <summary>
/// Represents a single line item within an order.
/// UnitPrice is a snapshot of the product price at the time of purchase —
/// it never changes even if the product price is updated later.
/// LineTotal is a computed property (not stored in DB) to avoid redundancy.
/// </summary>
public class OrderItem
{
    public int Id { get; set; }

    // ── Order FK ──────────────────────────────────────────────────────────
    [Required]
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;

    // ── Product FK ────────────────────────────────────────────────────────
    [Required]
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    /// <summary>
    /// Price per unit captured at the moment the order was placed.
    /// Immutable after creation — protects historical order accuracy.
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    [Range(0.01, 999999.99)]
    public decimal UnitPrice { get; set; }

    [Range(1, 1000, ErrorMessage = "Quantity must be between 1 and 1000.")]
    public int Quantity { get; set; }

    /// <summary>
    /// Computed in memory — not persisted to DB.
    /// EF Core ignores properties without a setter by default.
    /// </summary>
    [NotMapped]
    public decimal LineTotal => UnitPrice * Quantity;
}
