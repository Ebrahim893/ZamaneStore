using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Admin.Customers;

[Authorize]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<CustomerRow> Customers { get; private set; } = new();

    public async Task OnGetAsync()
    {
        var raw = await _db.Customers
            .AsNoTracking()
            .Select(c => new
            {
                c.Id,
                c.FullName,
                c.WhatsApp,
                c.Governorate,
                c.CreatedAt,
                OrderCount = c.Orders.Count(),
                TotalSpent = c.Orders
                    .Where(o => o.Status != OrderStatus.Cancelled)
                    .Sum(o => (decimal?)o.TotalAmount) ?? 0,
                LastOrderAt = c.Orders
                    .OrderByDescending(o => o.CreatedAt)
                    .Select(o => (DateTime?)o.CreatedAt)
                    .FirstOrDefault()
            })
            .ToListAsync();

        // Merge duplicates by WhatsApp in memory
        Customers = raw
            .GroupBy(c => c.WhatsApp.Trim())
            .Select(g => new CustomerRow
            {
                Id = g.Min(c => c.Id),          // أقدم ID
                FullName = g.First().FullName,
                WhatsApp = g.Key,
                Governorate = g.First().Governorate,
                OrderCount = g.Sum(c => c.OrderCount),   // مجموع الأوردرات
                TotalSpent = g.Sum(c => c.TotalSpent),   // مجموع الإنفاق
                LastOrderAt = g.Max(c => c.LastOrderAt),  // آخر أوردر
                CreatedAt = g.Min(c => c.CreatedAt)     // أقدم تاريخ
            })
            .OrderByDescending(c => c.LastOrderAt ?? c.CreatedAt)
            .ToList();
    }
}

public class CustomerRow
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string WhatsApp { get; set; } = string.Empty;
    public string Governorate { get; set; } = string.Empty;
    public int OrderCount { get; set; }
    public decimal TotalSpent { get; set; }
    public DateTime? LastOrderAt { get; set; }
    public DateTime CreatedAt { get; set; }
}