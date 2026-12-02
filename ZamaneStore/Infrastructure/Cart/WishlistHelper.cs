using System.Text.Json;

namespace ZamaneStore.Infrastructure.Cart;

/// <summary>
/// Represents a single item stored in the cookie-based wishlist.
/// </summary>
public class WishlistItem
{
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal? OriginalPrice { get; set; }
    public string? ImagePath { get; set; }
    public string Slug { get; set; } = string.Empty;
}

/// <summary>
/// Stateless helper that reads and writes the wishlist stored in an HTTP Cookie as JSON.
/// Mirrors CartSessionHelper exactly.
///
/// Cookie name : "ZS_WISH"
/// Expiry      : 90 days (rolling)
/// </summary>
public static class WishlistHelper
{
    private const string WishKey = "ZS_WISH";
    private static readonly TimeSpan WishExpiry = TimeSpan.FromDays(90);

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    // ── Read ──────────────────────────────────────────────────────────────
    public static List<WishlistItem> GetWishlist(HttpContext ctx)
    {
        var raw = ctx.Request.Cookies[WishKey];
        if (string.IsNullOrEmpty(raw)) return new();

        try
        {
            var json = Uri.UnescapeDataString(raw);
            return JsonSerializer.Deserialize<List<WishlistItem>>(json, _json) ?? new();
        }
        catch
        {
            return new();
        }
    }

    // ── Write ─────────────────────────────────────────────────────────────
    public static void SaveWishlist(HttpContext ctx, List<WishlistItem> items)
    {
        var json = JsonSerializer.Serialize(items, _json);
        var encoded = Uri.EscapeDataString(json);

        ctx.Response.Cookies.Append(WishKey, encoded, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = true,
            Expires = DateTimeOffset.UtcNow.Add(WishExpiry)
        });
    }

    // ── Toggle (Add if not exists, Remove if exists) ───────────────────────
    public static bool Toggle(HttpContext ctx, WishlistItem incoming)
    {
        var list = GetWishlist(ctx);
        var existing = list.FirstOrDefault(w => w.ProductId == incoming.ProductId);

        if (existing is not null)
        {
            list.Remove(existing);
            SaveWishlist(ctx, list);
            return false; // removed
        }
        else
        {
            list.Add(incoming);
            SaveWishlist(ctx, list);
            return true; // added
        }
    }

    // ── Remove ────────────────────────────────────────────────────────────
    public static void Remove(HttpContext ctx, int productId)
    {
        var list = GetWishlist(ctx);
        list.RemoveAll(w => w.ProductId == productId);
        SaveWishlist(ctx, list);
    }

    // ── Check ─────────────────────────────────────────────────────────────
    public static bool IsInWishlist(HttpContext ctx, int productId)
        => GetWishlist(ctx).Any(w => w.ProductId == productId);

    // ── Count ─────────────────────────────────────────────────────────────
    public static int GetCount(HttpContext ctx)
        => GetWishlist(ctx).Count;
}
