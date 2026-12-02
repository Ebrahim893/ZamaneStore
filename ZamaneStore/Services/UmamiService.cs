using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace ZamaneStore.Services;

public record SummaryDto(long Views, long Visits, long Visitors, long VisitDuration, double BounceRate);
public record MetricDto(string Name, long Views, long Visits, long Visitors);

public class UmamiService
{
    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly string _baseUrl, _user, _pass, _websiteId;
    private const string TokenKey = "umami:token";

    public UmamiService(HttpClient http, IMemoryCache cache, IConfiguration config)
    {
        _http = http;
        _cache = cache;
        _http.Timeout = TimeSpan.FromSeconds(15);
        _baseUrl = (config["Umami:BaseUrl"] ?? "").TrimEnd('/');
        _user = config["Umami:Username"] ?? "";
        _pass = config["Umami:Password"] ?? "";
        _websiteId = config["Umami:WebsiteId"] ?? "";
    }

    public Task<int> GetActiveAsync() => Cached("umami:active", 15, async () =>
    {
        using var doc = await GetJsonAsync($"/api/websites/{_websiteId}/active");
        return (int)Num(doc.RootElement, "visitors");
    });

    public Task<SummaryDto> GetSummaryAsync(string period) => Cached($"umami:sum:{period}", 30, async () =>
    {
        var (s, e) = Range(period);
        using var doc = await GetJsonAsync($"/api/websites/{_websiteId}/stats?startAt={s}&endAt={e}");
        var r = doc.RootElement;
        long views = Num(r, "pageviews"), visits = Num(r, "visits"),
             visitors = Num(r, "visitors"), bounces = Num(r, "bounces"), total = Num(r, "totaltime");
        return new SummaryDto(views, visits, visitors,
            visits > 0 ? total / visits : 0,
            visits > 0 ? Math.Round(bounces * 100.0 / visits, 1) : 0);
    });

    public Task<List<MetricDto>> GetMetricsAsync(string type, string period) =>
        Cached($"umami:m:{type}:{period}", 60, async () =>
        {
            var (s, e) = Range(period);
            using var doc = await GetJsonAsync(
                $"/api/websites/{_websiteId}/metrics/expanded?type={type}&startAt={s}&endAt={e}&limit=8");
            var list = new List<MetricDto>();
            foreach (var x in doc.RootElement.EnumerateArray())
            {
                var name = x.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                var views = Num(x, "pageviews");
                if (views == 0) views = Num(x, "views");
                if (views == 0) views = Num(x, "count");
                list.Add(new MetricDto(name, views, Num(x, "visits"), Num(x, "visitors")));
            }
            return list;
        });
  

    // ── helpers ──────────────────────────────────────────────────────────
    private async Task<T> Cached<T>(string key, int seconds, Func<Task<T>> factory)
    {
        var v = await _cache.GetOrCreateAsync(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(seconds);
            return factory();
        });
        return v!;
    }

    private async Task<string> GetTokenAsync()
    {
        if (_cache.TryGetValue(TokenKey, out string? t) && !string.IsNullOrEmpty(t)) return t;
        using var res = await _http.PostAsJsonAsync($"{_baseUrl}/api/auth/login",
            new { username = _user, password = _pass });
        res.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var token = doc.RootElement.GetProperty("token").GetString()!;
        _cache.Set(TokenKey, token, TimeSpan.FromHours(6));
        return token;
    }

    private async Task<JsonDocument> GetJsonAsync(string pathAndQuery)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var token = await GetTokenAsync();
            using var req = new HttpRequestMessage(HttpMethod.Get, _baseUrl + pathAndQuery);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var res = await _http.SendAsync(req);
            if (res.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                _cache.Remove(TokenKey);
                continue;
            }
            res.EnsureSuccessStatusCode();
            return JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        }
        throw new InvalidOperationException("Umami authentication failed");
    }

    // يقبل: رقم، أو نص رقمي ("13")، أو { value: ... }
    private static long Num(JsonElement root, string name)
        => root.TryGetProperty(name, out var e) ? ToLong(e) : 0;

    private static long ToLong(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Number => (long)e.GetDouble(),
        JsonValueKind.String => double.TryParse(e.GetString(),
            System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var d) ? (long)d : 0,
        JsonValueKind.Object when e.TryGetProperty("value", out var v) => ToLong(v),
        _ => 0
    };

    private static TimeZoneInfo Tz()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo"); }
        catch { return TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time"); }
    }

    private static (long start, long end) Range(string period)
    {
        var tz = Tz();
        var nowUtc = DateTime.UtcNow;
        var now = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz);
        var startLocal = period switch
        {
            "24hour" => now.AddHours(-24),
            "7day" => now.AddDays(-7),
            "30day" => now.AddDays(-30),
            "0week" => now.Date.AddDays(-(((int)now.DayOfWeek - (int)DayOfWeek.Saturday + 7) % 7)),
            "0month" => new DateTime(now.Year, now.Month, 1),
            _ => now.Date                       // 0day
        };
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(startLocal, DateTimeKind.Unspecified), tz);
        return (new DateTimeOffset(startUtc, TimeSpan.Zero).ToUnixTimeMilliseconds(),
                new DateTimeOffset(nowUtc, TimeSpan.Zero).ToUnixTimeMilliseconds());
    }
}