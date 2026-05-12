using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZamaneStore.Modules.Orders.Models;

public enum DiscountScopeType
{
    Product = 0,
    Category = 1
}

public class DiscountScope
{
    public int Id { get; set; }

    public int DiscountId { get; set; }
    public Discount Discount { get; set; } = null!;

    public DiscountScopeType ScopeType { get; set; }

    public int? ProductId { get; set; }
    public int? CategoryId { get; set; }
}

public class Discount
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public DiscountType DiscountType { get; set; }  // Percentage / FixedAmount

    [Column(TypeName = "decimal(18,2)")]
    public decimal DiscountValue { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime? StartsAt { get; set; }
    public DateTime? ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ── Navigation ────────────────────────────────────────────────────────
    public ICollection<DiscountScope> Scopes { get; set; } = new List<DiscountScope>();
}