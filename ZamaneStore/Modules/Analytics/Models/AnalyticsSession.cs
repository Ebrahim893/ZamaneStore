using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZamaneStore.Modules.Analytics.Models;

/// <summary>
/// One row per browser session. Every event references this via SessionId.
/// Created on first request; LastSeenAt updated on each subsequent hit.
/// </summary>
[Table("AnalyticsSessions")]
public class AnalyticsSession
{
    public long Id { get; set; }

    /// <summary>
    /// Stable session identifier. Priority order:
    ///   1. 'zs_sid' cookie (set by AnalyticsMiddleware, 30-day expiry)
    ///   2. SHA256(IP + UserAgent) — falls back when cookies are blocked
    /// </summary>
    [Required, MaxLength(100)]
    public string SessionId { get; set; } = string.Empty;

    public DateTime FirstSeenAt { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;

    [MaxLength(50)] public string? IpAddress { get; set; }
    [MaxLength(500)] public string? UserAgent { get; set; }

    /// <summary>'Mobile' | 'Tablet' | 'Desktop'</summary>
    [MaxLength(20)] public string? DeviceType { get; set; }

    [MaxLength(50)] public string? Browser { get; set; }
    [MaxLength(100)] public string? Country { get; set; }
    [MaxLength(100)] public string? City { get; set; }

    /// <summary>Full HTTP Referer header value on the first request of this session.</summary>
    [MaxLength(1000)] public string? Referrer { get; set; }

    /// <summary>Domain extracted from Referrer, e.g. "google.com", "facebook.com".</summary>
    [MaxLength(200)] public string? ReferrerDomain { get; set; }

    // ── UTM campaign parameters ───────────────────────────────────────────
    [MaxLength(200)] public string? UtmSource { get; set; }
    [MaxLength(200)] public string? UtmMedium { get; set; }
    [MaxLength(200)] public string? UtmCampaign { get; set; }

    // Navigation
    public ICollection<AnalyticsEvent> Events { get; set; } = new List<AnalyticsEvent>();
}