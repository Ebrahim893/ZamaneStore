using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZamaneStore.Modules.Analytics.Models;

/// <summary>
/// Pre-aggregated daily KPI snapshot written by AnalyticsAggregationService.
/// The dashboard reads from this table (one row per day) rather than
/// scanning the full AnalyticsEvents table on every page load.
/// </summary>
[Table("AnalyticsDailySnapshots")]
public class AnalyticsDailySnapshot
{
    public long Id { get; set; }

    /// <summary>UTC date this snapshot covers, stored as 'YYYY-MM-DD'.</summary>
    [Required, MaxLength(10)]
    public string SnapshotDate { get; set; } = string.Empty;

    // ── Traffic ───────────────────────────────────────────────────────────
    public int TotalSessions { get; set; }
    public int UniqueVisitors { get; set; }
    public int TotalPageViews { get; set; }

    // ── Funnel ────────────────────────────────────────────────────────────
    /// <summary>Distinct sessions that fired at least one AddToCart event.</summary>
    public int AddToCartSessions { get; set; }

    /// <summary>Distinct sessions that reached /Checkout/Index.</summary>
    public int CheckoutSessions { get; set; }

    /// <summary>Sessions that completed checkout (placed an order).</summary>
    public int CompletedOrders { get; set; }

    // ── Financial ─────────────────────────────────────────────────────────
    [Column(TypeName = "decimal(18,2)")]
    public decimal GrossSales { get; set; }   // SubTotal of all orders

    [Column(TypeName = "decimal(18,2)")]
    public decimal ShippingRevenue { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal NetSales { get; set; }   // GrossSales - discounts/refunds

    [Column(TypeName = "decimal(18,2)")]
    public decimal AverageOrderValue { get; set; }   // GrossSales / CompletedOrders

    // ── Audience ──────────────────────────────────────────────────────────
    public int MobileVisitors { get; set; }
    public int DesktopVisitors { get; set; }
    public int TabletVisitors { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Per-product daily performance metrics.
/// Powers the product analytics table and sell-through rate calculation.
/// </summary>
[Table("AnalyticsProductStats")]
public class AnalyticsProductStats
{
    public long Id { get; set; }

    [Required, MaxLength(10)]
    public string SnapshotDate { get; set; } = string.Empty;

    public int ProductId { get; set; }

    [Required, MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    public int Views { get; set; }
    public int AddToCartCount { get; set; }
    public int UnitsSold { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Revenue { get; set; }

    public int StockAtSnapshot { get; set; }

    /// <summary>
    /// Sell-through Rate = UnitsSold / (UnitsSold + StockAtSnapshot)
    /// Expressed as a fraction 0.0–1.0. Multiply by 100 for percentage display.
    /// A high sell-through (>0.8) means the product is selling fast.
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal SellThroughRate { get; set; }
}