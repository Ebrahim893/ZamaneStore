using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;

namespace ZamaneStore.Modules.Shipping.Services;

public interface IShippingService
{
    Task<decimal> CalculateShippingAsync(string governorate, decimal subtotal);
    Task<Dictionary<string, decimal>> GetAllRatesAsync();
}

public class ShippingService : IShippingService
{
    private readonly AppDbContext _db;

    public ShippingService(AppDbContext db) => _db = db;

    public async Task<decimal> CalculateShippingAsync(string governorate, decimal subtotal)
    {
        var rate = await _db.ShippingRates
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Governorate == governorate);

        if (rate is null) return 60m;  // default fallback rate

        // Free shipping threshold check
        if (rate.FreeShippingAbove > 0 && subtotal >= rate.FreeShippingAbove)
            return 0m;

        return rate.Rate;
    }

    public async Task<Dictionary<string, decimal>> GetAllRatesAsync()
        => await _db.ShippingRates
            .AsNoTracking()
            .OrderBy(s => s.Governorate)
            .ToDictionaryAsync(s => s.Governorate, s => s.Rate);
}