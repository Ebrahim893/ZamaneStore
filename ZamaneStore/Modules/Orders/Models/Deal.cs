using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZamaneStore.Modules.Orders.Models;

public enum DealScopeType
{
    All = 0,  // كل المنتجات
    Product = 1,  // منتج معين
    Category = 2   // كاتيجوري معينة
}

/// <summary>
/// نطاق العرض — كل صف بيحدد إيه اللي العرض بيغطيه
/// مثال: عرض واحد ممكن يغطي Category 1 + Category 2 + Product 5
/// </summary>
public class DealScope
{
    public int Id { get; set; }

    public int DealId { get; set; }
    public Deal Deal { get; set; } = null!;

    public DealScopeType ScopeType { get; set; }

    public int? ProductId { get; set; }
    public int? CategoryId { get; set; }
}

/// <summary>
/// عرض BOGO — اشتري X واخد Y مجاناً
/// بيتطبق أوتوماتيك على الكارت بدون كود
/// </summary>
public class Deal
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;  // e.g. "Summer Buy2Get1"

    /// <summary>لازم يشتري كام عشان يستحق العرض</summary>
    public int BuyQuantity { get; set; } = 1;

    /// <summary>هياخد كام قطعة مجاناً</summary>
    public int GetQuantity { get; set; } = 1;

    public bool IsActive { get; set; } = true;

    public DateTime? StartsAt { get; set; }
    public DateTime? ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ── Navigation ────────────────────────────────────────────────────────
    public ICollection<DealScope> Scopes { get; set; } = new List<DealScope>();
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}