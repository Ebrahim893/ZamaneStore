using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZamaneStore.Modules.Orders.Models;

/// <summary>
/// Represents the lifecycle stage of an order.
/// Transitions: Pending → Confirmed → Shipped → Delivered
///          or: Pending/Confirmed → Cancelled
/// </summary>
public enum OrderStatus
{
    /// <summary>Order placed, awaiting admin confirmation.</summary>
    Pending = 0,

    /// <summary>Admin confirmed the order; preparing for shipment.</summary>
    Confirmed = 1,

    /// <summary>Handed to courier; in transit to customer.</summary>
    Shipped = 2,

    /// <summary>Successfully delivered to customer. COD collected.</summary>
    Delivered = 3,

    /// <summary>Order was cancelled before delivery.</summary>
    Cancelled = 4
}

/// <summary>
/// Represents a customer's placed order.
/// Payment is always Cash on Delivery (COD) — no online payment gateway needed.
/// Financial totals are stored as a snapshot: SubTotal + ShippingCost = TotalAmount.
/// These are immutable after placement to preserve historical accuracy even if
/// product prices or shipping rates change later.
/// </summary>
public class Order
{
    public int Id { get; set; }

    // ── Customer (Guest Checkout) ─────────────────────────────────────────
    [Required]
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    // ── Financial Snapshot ────────────────────────────────────────────────
    // ── Promo Code ────────────────────────────────────────────────────────
    public int? PromoCodeId { get; set; }
    public PromoCode? PromoCode { get; set; }


    [Column(TypeName = "decimal(18,2)")]
    public decimal DiscountAmount { get; set; } = 0;

    // ── Deal ──────────────────────────────────────────────────────────────
    public int? DealId { get; set; }
    public Deal? Deal { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal DealDiscountAmount { get; set; } = 0;
    // ── Product Discount ──────────────────────────────────────────────────
    [Column(TypeName = "decimal(18,2)")]
    public decimal ProductDiscountAmount { get; set; } = 0;
    /// <summary>Sum of all OrderItem line totals at time of placement.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal SubTotal { get; set; }

    /// <summary>
    /// Shipping cost looked up from ShippingRate at time of placement.
    /// Stored here so rate changes don't affect placed orders.
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal ShippingCost { get; set; }

    /// <summary>SubTotal + ShippingCost. Authoritative total for this order.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }

    // ── Status & Payment ──────────────────────────────────────────────────
    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    /// <summary>
    /// Always "Cash on Delivery" for ZamaneStore.
    /// Stored as a string to accommodate future payment methods
    /// without a schema change.
    /// </summary>
    [MaxLength(50)]
    public string PaymentMethod { get; set; } = "Cash on Delivery";

    [MaxLength(1000)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid ConfirmationToken { get; set; } = Guid.NewGuid();

    public DateTime? UpdatedAt { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
}
