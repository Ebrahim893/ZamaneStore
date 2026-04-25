using System.Text.Json;

namespace ZamaneStore.Infrastructure.Cart;

/// <summary>
/// Represents a single item stored in the session-based cart.
/// Kept deliberately flat — no navigation properties needed.
/// </summary>
public class CartItem
{
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public string? ImagePath { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public decimal LineTotal => Price * Quantity;
}

/// <summary>
/// Stateless helper that reads and writes the cart stored in ISession as JSON.
/// Injected nowhere — called directly from PageModels via static methods.
///
/// Session key: "ZS_CART"
/// Cart data: JSON-serialized List&lt;CartItem&gt;
/// </summary>
public static class CartSessionHelper
{
    private const string CartKey = "ZS_CART";

    // ── Read ──────────────────────────────────────────────────────────────
    public static List<CartItem> GetCart(ISession session)
    {
        var json = session.GetString(CartKey);
        if (string.IsNullOrEmpty(json))
            return new List<CartItem>();

        try
        {
            return JsonSerializer.Deserialize<List<CartItem>>(json)
                   ?? new List<CartItem>();
        }
        catch
        {
            return new List<CartItem>();
        }
    }

    // ── Write ─────────────────────────────────────────────────────────────
    public static void SaveCart(ISession session, List<CartItem> cart)
    {
        var json = JsonSerializer.Serialize(cart);
        session.SetString(CartKey, json);
    }

    // ── Add / Update ──────────────────────────────────────────────────────
    public static void AddOrUpdate(ISession session, CartItem incoming)
    {
        var cart = GetCart(session);
        var existing = cart.FirstOrDefault(c => c.ProductId == incoming.ProductId);

        if (existing is not null)
            existing.Quantity += incoming.Quantity;
        else
            cart.Add(incoming);

        SaveCart(session, cart);
    }

    // ── Remove ────────────────────────────────────────────────────────────
    public static void Remove(ISession session, int productId)
    {
        var cart = GetCart(session);
        cart.RemoveAll(c => c.ProductId == productId);
        SaveCart(session, cart);
    }

    // ── Update Quantity ───────────────────────────────────────────────────
    public static void UpdateQuantity(ISession session, int productId, int quantity)
    {
        var cart = GetCart(session);
        var item = cart.FirstOrDefault(c => c.ProductId == productId);
        if (item is null) return;

        if (quantity <= 0)
            cart.RemoveAll(c => c.ProductId == productId);
        else
            item.Quantity = quantity;

        SaveCart(session, cart);
    }

    // ── Clear ─────────────────────────────────────────────────────────────
    public static void ClearCart(ISession session)
        => session.Remove(CartKey);

    // ── Helpers ───────────────────────────────────────────────────────────
    public static int GetItemCount(ISession session)
        => GetCart(session).Sum(c => c.Quantity);

    public static decimal GetSubTotal(ISession session)
        => GetCart(session).Sum(c => c.LineTotal);
}
