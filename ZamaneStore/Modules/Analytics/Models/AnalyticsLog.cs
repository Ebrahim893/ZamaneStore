using System.ComponentModel.DataAnnotations;

namespace ZamaneStore.Modules.Analytics.Models;

/// <summary>
/// Lightweight page-view and funnel event record written asynchronously
/// by AnalyticsMiddleware. Uses long Id for high-volume sequential inserts.
///
/// EventType values:
///   "PageView"   — any normal page request
///   "AddToCart"  — request to /Cart/*
///   "Checkout"   — request to /Checkout/*
/// </summary>
public class AnalyticsLog
{
    /// <summary>Long PK for high-volume insert performance (avoids int overflow).</summary>
    public long Id { get; set; }

    [Required]
    [MaxLength(500)]
    public string Path { get; set; } = string.Empty;

    /// <summary>UTC timestamp — always store UTC, display in local time on dashboard.</summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Visitor's remote IP. May be null behind some proxies.
    /// Stored for geo analysis — not used for user identification.
    /// </summary>
    [MaxLength(50)]
    public string? IpAddress { get; set; }

    /// <summary>
    /// Lightweight session fingerprint derived from IP + User-Agent hash,
    /// or the 'zs_sid' cookie if present. Used to count unique visitors
    /// without requiring authentication or persistent cookies.
    /// </summary>
    [MaxLength(100)]
    public string? SessionId { get; set; }

    /// <summary>Funnel stage: "PageView" | "AddToCart" | "Checkout".</summary>
    [MaxLength(50)]
    public string? EventType { get; set; }
}
