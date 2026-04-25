using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Shipping.Models;

namespace ZamaneStore.Modules.Shipping.Services;

// ── Interface ─────────────────────────────────────────────────────────────

public interface IShippingService
{
    /// <summary>
    /// Calculates the shipping cost for a given governorate and order subtotal.
    /// Returns 0 when the free-shipping threshold is met.
    /// Returns a default fallback rate when the governorate is not found.
    /// </summary>
    Task<decimal> CalculateShippingAsync(string governorate, decimal subtotal);

    /// <summary>
    /// Returns all governorate rates as a sorted dictionary for populating
    /// the checkout dropdown (Governorate → Rate).
    /// </summary>
    Task<List<ShippingRate>> GetAllRatesAsync();

    /// <summary>Returns a single rate record, or null if not found.</summary>
    Task<ShippingRate?> GetRateByGovernorateAsync(string governorate);
}

// ── Implementation ────────────────────────────────────────────────────────

public class ShippingService : IShippingService
{
    private readonly AppDbContext _db;

    /// <summary>
    /// Fallback flat rate in EGP applied when no matching governorate is found.
    /// Covers edge cases (typos, new governorates not yet in the seed data).
    /// </summary>
    private const decimal DefaultFallbackRate = 60m;

    public ShippingService(AppDbContext db) => _db = db;

    // ─────────────────────────────────────────────────────────────────────
    public async Task<decimal> CalculateShippingAsync(string governorate, decimal subtotal)
    {
        if (string.IsNullOrWhiteSpace(governorate))
            return DefaultFallbackRate;

        var rate = await _db.ShippingRates
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Governorate == governorate);

        if (rate is null)
            return DefaultFallbackRate;

        // Free shipping when subtotal meets or exceeds the threshold
        if (rate.FreeShippingAbove > 0 && subtotal >= rate.FreeShippingAbove)
            return 0m;

        return rate.Rate;
    }

    // ─────────────────────────────────────────────────────────────────────
    public async Task<List<ShippingRate>> GetAllRatesAsync()
        => await _db.ShippingRates
            .AsNoTracking()
            .OrderBy(s => s.Governorate)
            .ToListAsync();

    // ─────────────────────────────────────────────────────────────────────
    public async Task<ShippingRate?> GetRateByGovernorateAsync(string governorate)
        => await _db.ShippingRates
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Governorate == governorate);
}
