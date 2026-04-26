using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace ZamaneStore.Modules.Analytics.Services;

/// <summary>
/// Lightweight IP geolocation service.
///
/// Strategy (zero external dependencies, free, no API key):
///   Uses ip-api.com free tier (45 req/min, batch up to 100 IPs).
///   Results are cached indefinitely in-memory (IPs don't change country).
///   Private/loopback IPs return a "Local" placeholder.
///   On failure, returns null — analytics continues without geo data.
///
/// For production at scale: swap ip-api.com with the free MaxMind
/// GeoLite2 CSV database (local file, zero network, GDPR-safe).
/// </summary>
public interface IGeoIpService
{
    Task<GeoLocation?> LookupAsync(string? ipAddress);
}

public record GeoLocation(
    string Country,
    string CountryCode,
    string City,
    string Region
);

public class GeoIpService : IGeoIpService
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<GeoIpService> _logger;

    // Permanent cache — IP-to-country mapping never changes
    private static readonly ConcurrentDictionary<string, GeoLocation?> _cache = new();

    // Queue for batch lookups
    private static readonly ConcurrentQueue<string> _pendingLookups = new();

    // Known private/local IP prefixes — never sent to external API
    private static readonly string[] _privateRanges =
    [
        "127.", "::1", "10.", "192.168.", "172.16.", "172.17.",
        "172.18.", "172.19.", "172.20.", "172.21.", "172.22.", "172.23.",
        "172.24.", "172.25.", "172.26.", "172.27.", "172.28.", "172.29.",
        "172.30.", "172.31.", "0.0.0.0", "::ffff:127."
    ];

    // Country flag emoji map for common countries
    private static readonly Dictionary<string, string> _flagMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EG"] = "🇪🇬",
        ["SA"] = "🇸🇦",
        ["AE"] = "🇦🇪",
        ["US"] = "🇺🇸",
        ["GB"] = "🇬🇧",
        ["DE"] = "🇩🇪",
        ["FR"] = "🇫🇷",
        ["MA"] = "🇲🇦",
        ["JO"] = "🇯🇴",
        ["KW"] = "🇰🇼",
        ["QA"] = "🇶🇦",
        ["OM"] = "🇴🇲",
        ["LB"] = "🇱🇧",
        ["IQ"] = "🇮🇶",
        ["LY"] = "🇱🇾",
        ["TN"] = "🇹🇳",
        ["DZ"] = "🇩🇿",
        ["SD"] = "🇸🇩",
        ["TR"] = "🇹🇷",
        ["IT"] = "🇮🇹",
        ["ES"] = "🇪🇸",
        ["CA"] = "🇨🇦",
        ["AU"] = "🇦🇺",
        ["IN"] = "🇮🇳",
        ["PK"] = "🇵🇰",
        ["NG"] = "🇳🇬",
        ["ZA"] = "🇿🇦",
    };

    public GeoIpService(IHttpClientFactory httpFactory, ILogger<GeoIpService> logger)
    {
        _httpFactory = httpFactory;
        _logger = logger;
    }

    public async Task<GeoLocation?> LookupAsync(string? ipAddress)
    {
        if (string.IsNullOrWhiteSpace(ipAddress))
            return null;

        // Private/local IPs
        if (_privateRanges.Any(p => ipAddress.StartsWith(p, StringComparison.Ordinal)))
            return new GeoLocation("Local", "XX", "Local", "Local");

        // Cache hit
        if (_cache.TryGetValue(ipAddress, out var cached))
            return cached;

        // Cache miss — call ip-api.com
        try
        {
            var client = _httpFactory.CreateClient("GeoIp");
            var response = await client.GetFromJsonAsync<IpApiResponse>(
                $"http://ip-api.com/json/{ipAddress}?fields=status,country,countryCode,regionName,city");

            if (response?.Status == "success")
            {
                var geo = new GeoLocation(
                    Country: response.Country ?? "Unknown",
                    CountryCode: response.CountryCode ?? "??",
                    City: response.City ?? "Unknown",
                    Region: response.RegionName ?? "Unknown"
                );
                _cache[ipAddress] = geo;
                return geo;
            }

            _cache[ipAddress] = null;   // cache the failure too
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "GeoIp lookup failed for {IP}", ipAddress);
            return null;
        }
    }

    /// <summary>Returns the flag emoji for a country code, or 🌍 as fallback.</summary>
    public static string GetFlag(string? countryCode)
        => countryCode is not null && _flagMap.TryGetValue(countryCode, out var flag) ? flag : "🌍";

    // ── ip-api.com response shape ─────────────────────────────────────────
    private record IpApiResponse(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("country")] string? Country,
        [property: JsonPropertyName("countryCode")] string? CountryCode,
        [property: JsonPropertyName("regionName")] string? RegionName,
        [property: JsonPropertyName("city")] string? City
    );
}