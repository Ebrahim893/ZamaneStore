using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZamaneStore.Modules.Orders.Models;

public enum DiscountType
{
    Percentage = 0,  // خصم نسبة مئوية
    FixedAmount = 1   // خصم مبلغ ثابت بالجنيه
}

public class PromoCode
{
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;          // e.g. SAVE20

    public DiscountType DiscountType { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal DiscountValue { get; set; }                // 20 = 20% أو 20 جنيه

    [Column(TypeName = "decimal(18,2)")]
    public decimal MinOrderAmount { get; set; } = 0;          // أقل مبلغ للأوردر

    public int? MaxUses { get; set; }                         // null = unlimited
    public int UsedCount { get; set; } = 0;

    public DateTime? ExpiresAt { get; set; }                  // null = مفيش انتهاء
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ── Navigation ────────────────────────────────────────────────────────
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}