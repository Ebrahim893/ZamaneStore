using System.ComponentModel.DataAnnotations;

namespace ZamaneStore.Modules.Analytics.Models;

public class AnalyticsLog
{
    public long Id { get; set; }           // long for high-volume insert performance

    [MaxLength(500)]
    public string Path { get; set; } = string.Empty;

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    [MaxLength(50)]
    public string? IpAddress { get; set; }

    // Lightweight session fingerprint (no cookies needed)
    [MaxLength(100)]
    public string? SessionId { get; set; }

    // Funnel stage tracking
    [MaxLength(50)]
    public string? EventType { get; set; }  // "PageView" | "AddToCart" | "Checkout"
}