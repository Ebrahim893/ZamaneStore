using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZamaneStore.Modules.Analytics.Models;

/// <summary>
/// Controlled vocabulary for all trackable user actions.
/// Stored as string in DB for readability and forward compatibility.
/// </summary>
public static class AnalyticsEventType
{
    public const string SessionStart = "SessionStart";
    public const string PageView = "PageView";
    public const string ProductView = "ProductView";
    public const string CartViewed = "CartViewed";
    public const string AddToCart = "AddToCart";
    public const string CheckoutStarted = "CheckoutStarted";
    public const string CheckoutCompleted = "CheckoutCompleted";
}

/// <summary>
/// Immutable event log — one row per discrete user action.
///
/// IDEMPOTENCY GUARANTEE:
///   Every event is assigned a client-generated IdempotencyKey (GUID)
///   before being sent to the server. The database has a UNIQUE constraint
///   on this column. We use INSERT OR IGNORE (EF: ExecuteSqlRaw with
///   conflict handling) so that duplicate events from page refreshes,
///   double-clicks, or network retries are silently discarded.
///
///   The key is generated once per action (e.g. one GUID per "Add to Cart"
///   button click) and stored in TempData/session until consumed.
/// </summary>
[Table("AnalyticsEvents")]
public class AnalyticsEvent
{
    public long Id { get; set; }

    /// <summary>
    /// Client-generated GUID. The DB UNIQUE INDEX on this column
    /// is the only guarantee of idempotency — never trust the application
    /// layer alone to deduplicate.
    /// </summary>
    [Required, MaxLength(36)]
    public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString();

    /// <summary>FK to AnalyticsSessions.SessionId (not the PK — the string key).</summary>
    [Required, MaxLength(100)]
    public string SessionId { get; set; } = string.Empty;

    /// <summary>See <see cref="AnalyticsEventType"/> constants.</summary>
    [Required, MaxLength(50)]
    public string EventType { get; set; } = string.Empty;

    /// <summary>Raw URL path, e.g. /Products/Detail.</summary>
    [Required, MaxLength(500)]
    public string Path { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable page name resolved by PageNameResolver.
    /// e.g. '/Products/Detail' + id=5 → 'Product: Leather Wallet'
    /// </summary>
    [MaxLength(300)]
    public string? PageName { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    // ── Event-specific payload ────────────────────────────────────────────
    // These are nullable — only populated for relevant event types.

    /// <summary>Populated for ProductView, AddToCart events.</summary>
    public int? ProductId { get; set; }

    [MaxLength(200)]
    public string? ProductName { get; set; }

    /// <summary>Populated for AddToCart events.</summary>
    public int? Quantity { get; set; }

    /// <summary>Populated for CheckoutCompleted events.</summary>
    public int? OrderId { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? OrderValue { get; set; }

    // Navigation
    public AnalyticsSession? Session { get; set; }
}