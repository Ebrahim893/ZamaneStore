using System.Text.Json;

namespace ZamaneStore.Infrastructure.Cart;

/// <summary>
/// Represents a single item stored in the cookie-based cart.
/// Kept deliberately flat — no navigation properties needed.
/// </summary>
public class CartItem
{
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public string? ImagePath { get; set; }

    // ← غير السطر ده
    public string CheckoutKey { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonIgnore]
    public decimal LineTotal => Price * Quantity;
}

/// <summary>
/// Stateless helper that reads and writes the cart stored in an HTTP Cookie as JSON.
/// Survives server restarts, app-pool recycles, and browser closes (persistent cookie).
///
/// Cookie name : "ZS_CART"
/// Cart data   : JSON-serialized List&lt;CartItem&gt; (URL-encoded)
/// Expiry      : 30 days (rolling — refreshed on every write)
/// Max size    : ~4 KB browser limit — safe for typical carts (< 20 items)
/// </summary>
public static class CartSessionHelper
{
    // اسم الكلاس فضل CartSessionHelper عشان مش محتاج تغير أي حاجة في باقي الكود
    private const string CartKey = "ZS_CART";
    private static readonly TimeSpan CartExpiry = TimeSpan.FromDays(30);

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    // ── Read ──────────────────────────────────────────────────────────────
    public static List<CartItem> GetCart(ISession session)
        => GetCart(GetHttpContext(session));

    public static List<CartItem> GetCart(HttpContext ctx)
    {
        var raw = ctx.Request.Cookies[CartKey];
        if (string.IsNullOrEmpty(raw)) return new();

        try
        {
            var json = Uri.UnescapeDataString(raw);
            return JsonSerializer.Deserialize<List<CartItem>>(json, _json)
                   ?? new();
        }
        catch
        {
            return new();
        }
    }

    // ── Write ─────────────────────────────────────────────────────────────
    public static void SaveCart(ISession session, List<CartItem> cart)
        => SaveCart(GetHttpContext(session), cart);

    public static void SaveCart(HttpContext ctx, List<CartItem> cart)
    {
        var json = JsonSerializer.Serialize(cart, _json);
        var encoded = Uri.EscapeDataString(json);

        ctx.Response.Cookies.Append(CartKey, encoded, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = true,           // HTTPS فقط على الـ production
            Expires = DateTimeOffset.UtcNow.Add(CartExpiry)
        });
    }

    // ── Add / Update ──────────────────────────────────────────────────────
    public static void AddOrUpdate(HttpContext ctx, CartItem incoming)
    {
        var cart = GetCart(ctx);
        var existing = cart.FirstOrDefault(c => c.ProductId == incoming.ProductId);

        if (existing is not null)
            existing.Quantity += incoming.Quantity;
        else
        {
            // ← ولّد الـ key مرة واحدة هنا بس
            incoming.CheckoutKey = Guid.NewGuid().ToString();
            cart.Add(incoming);
        }

        SaveCart(ctx, cart);
    }

    // ── Remove ────────────────────────────────────────────────────────────
    public static void Remove(ISession session, int productId)
        => Remove(GetHttpContext(session), productId);

    public static void Remove(HttpContext ctx, int productId)
    {
        var cart = GetCart(ctx);
        cart.RemoveAll(c => c.ProductId == productId);
        SaveCart(ctx, cart);
    }

    // ── Update Quantity ───────────────────────────────────────────────────
    public static void UpdateQuantity(ISession session, int productId, int quantity)
        => UpdateQuantity(GetHttpContext(session), productId, quantity);

    public static void UpdateQuantity(HttpContext ctx, int productId, int quantity)
    {
        var cart = GetCart(ctx);
        var item = cart.FirstOrDefault(c => c.ProductId == productId);
        if (item is null) return;

        if (quantity <= 0)
            cart.RemoveAll(c => c.ProductId == productId);
        else
            item.Quantity = quantity;

        SaveCart(ctx, cart);
    }

    // ── Clear ─────────────────────────────────────────────────────────────
    public static void ClearCart(ISession session)
        => ClearCart(GetHttpContext(session));

    public static void ClearCart(HttpContext ctx)
        => ctx.Response.Cookies.Delete(CartKey);

    // ── Helpers ───────────────────────────────────────────────────────────
    public static int GetItemCount(ISession session)
        => GetCart(GetHttpContext(session)).Sum(c => c.Quantity);

    public static decimal GetSubTotal(ISession session)
        => GetCart(GetHttpContext(session)).Sum(c => c.LineTotal);

    // ── Internal: نجيب الـ HttpContext من الـ ISession ────────────────────
    // كل الـ PageModels بتبعت HttpContext.Session —
    // بنجيب منه الـ HttpContext الأصلي عبر IServiceProvider
    private static HttpContext GetHttpContext(ISession session)
    {
        // ISession في ASP.NET Core بيتنفذ عبر DistributedSession
        // اللي بيحتفظ بـ reference للـ HttpContext في الـ IHttpContextAccessor
        // أسهل حل: نستخدم static accessor
        return _httpContextAccessor?.HttpContext
               ?? throw new InvalidOperationException(
                   "CartSessionHelper: IHttpContextAccessor not initialized. " +
                   "Call CartSessionHelper.Initialize(accessor) in Program.cs.");
    }

    // ── Static accessor (يتعمل inject مرة واحدة في Program.cs) ───────────
    private static IHttpContextAccessor? _httpContextAccessor;

    public static void Initialize(IHttpContextAccessor accessor)
        => _httpContextAccessor = accessor;
}