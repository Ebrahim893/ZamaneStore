using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;

namespace ZamaneStore.Modules.Analytics.Services;

/// <summary>
/// Maps raw URL paths to human-readable page names for the analytics dashboard.
///
/// Examples:
///   /                          → 'Home'
///   /Products/Index            → 'All Products'
///   /Products/Detail?id=5     → 'Product: Leather Wallet'
///   /Cart/Index                → 'Shopping Cart'
///   /Checkout/Index            → 'Checkout'
///   /Checkout/Confirmation     → 'Order Confirmation'
///   /Categories                → 'Categories'
///   /Admin/Dashboard           → '[Admin] Dashboard'
///
/// Product names are resolved from the DB and cached in-memory for 10 minutes
/// to avoid a DB hit on every page view.
/// </summary>
public class PageNameResolver
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly Dictionary<int, (string Name, DateTime CachedAt)> _productCache = new();
    private readonly TimeSpan _cacheTtl = TimeSpan.FromMinutes(10);

    public PageNameResolver(IServiceScopeFactory scopeFactory)
        => _scopeFactory = scopeFactory;

    public async Task<string> ResolveAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? "/";
        var query = context.Request.Query;

        // ── Static mappings ───────────────────────────────────────────────
        if (path == "/" || path == "/index") return "Home";
        if (path == "/products/index") return "All Products";
        if (path == "/cart/index") return "Shopping Cart";
        if (path == "/checkout/index") return "Checkout";
        if (path == "/checkout/confirmation") return "Order Confirmation";
        if (path == "/categories") return "Categories";
        if (path == "/privacy") return "Privacy Policy";
        if (path == "/error") return "Error Page";

        // ── Dynamic: Product detail ───────────────────────────────────────
        if (path == "/products/detail" || path.StartsWith("/products/detail"))
        {
            if (query.TryGetValue("id", out var idStr) && int.TryParse(idStr, out var pid))
            {
                var productName = await GetProductNameAsync(pid);
                return productName is not null ? $"Product: {productName}" : "Product Detail";
            }
            return "Product Detail";
        }

        // ── Admin pages ───────────────────────────────────────────────────
        if (path.StartsWith("/admin/"))
        {
            var segment = path["/admin/".Length..].Split('/')[0];
            return $"[Admin] {Capitalize(segment)}";
        }

        // ── Category pages ────────────────────────────────────────────────
        if (path.StartsWith("/categories/"))
        {
            var segment = path["/categories/".Length..];
            return $"Category: {Capitalize(segment.Replace("-", " "))}";
        }

        // ── Fallback: capitalize path segments ────────────────────────────
        var parts = path.Trim('/').Split('/');
        return string.Join(" › ", parts.Select(Capitalize));
    }

    // ─────────────────────────────────────────────────────────────────────
    private async Task<string?> GetProductNameAsync(int productId)
    {
        if (_productCache.TryGetValue(productId, out var cached) &&
            DateTime.UtcNow - cached.CachedAt < _cacheTtl)
        {
            return cached.Name;
        }

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var product = await db.Products
                .AsNoTracking()
                .Where(p => p.Id == productId)
                .Select(p => p.Name)
                .FirstOrDefaultAsync();

            if (product is not null)
                _productCache[productId] = (product, DateTime.UtcNow);

            return product;
        }
        catch { return null; }
    }

    private static string Capitalize(string s)
        => string.IsNullOrEmpty(s) ? s
         : char.ToUpper(s[0]) + s[1..];
}