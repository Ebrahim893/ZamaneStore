using Microsoft.EntityFrameworkCore;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Catalog.Models;
using ZamaneStore.Modules.Orders.Models;
using ZamaneStore.Modules.Shipping.Models;

namespace ZamaneStore.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<ShippingRate> ShippingRates => Set<ShippingRate>();
    public DbSet<AnalyticsLog> AnalyticsLogs => Set<AnalyticsLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ── Indexes for query performance ──────────────────────────────────
        modelBuilder.Entity<AnalyticsLog>()
            .HasIndex(a => a.Timestamp);          // fast date-range queries

        modelBuilder.Entity<AnalyticsLog>()
            .HasIndex(a => a.Path);               // fast funnel queries

        modelBuilder.Entity<ShippingRate>()
            .HasIndex(s => s.Governorate)
            .IsUnique();                          // one rate per governorate

        modelBuilder.Entity<Product>()
            .HasIndex(p => p.IsActive);           // fast catalog filtering

        // ── Seed: Egyptian Governorates Shipping Rates ─────────────────────
        modelBuilder.Entity<ShippingRate>().HasData(
            new ShippingRate { Id = 1, Governorate = "Cairo", Rate = 35, FreeShippingAbove = 500 },
            new ShippingRate { Id = 2, Governorate = "Giza", Rate = 35, FreeShippingAbove = 500 },
            new ShippingRate { Id = 3, Governorate = "Alexandria", Rate = 45, FreeShippingAbove = 600 },
            new ShippingRate { Id = 4, Governorate = "Aswan", Rate = 70, FreeShippingAbove = 0 },
            new ShippingRate { Id = 5, Governorate = "Asyut", Rate = 65, FreeShippingAbove = 0 },
            new ShippingRate { Id = 6, Governorate = "Beheira", Rate = 50, FreeShippingAbove = 0 },
            new ShippingRate { Id = 7, Governorate = "Beni Suef", Rate = 55, FreeShippingAbove = 0 },
            new ShippingRate { Id = 8, Governorate = "Dakahlia", Rate = 50, FreeShippingAbove = 0 },
            new ShippingRate { Id = 9, Governorate = "Damietta", Rate = 55, FreeShippingAbove = 0 },
            new ShippingRate { Id = 10, Governorate = "Faiyum", Rate = 55, FreeShippingAbove = 0 },
            new ShippingRate { Id = 11, Governorate = "Gharbia", Rate = 50, FreeShippingAbove = 0 },
            new ShippingRate { Id = 12, Governorate = "Ismailia", Rate = 55, FreeShippingAbove = 0 },
            new ShippingRate { Id = 13, Governorate = "Kafr El Sheikh", Rate = 55, FreeShippingAbove = 0 },
            new ShippingRate { Id = 14, Governorate = "Luxor", Rate = 70, FreeShippingAbove = 0 },
            new ShippingRate { Id = 15, Governorate = "Matruh", Rate = 80, FreeShippingAbove = 0 },
            new ShippingRate { Id = 16, Governorate = "Minya", Rate = 60, FreeShippingAbove = 0 },
            new ShippingRate { Id = 17, Governorate = "Monufia", Rate = 50, FreeShippingAbove = 0 },
            new ShippingRate { Id = 18, Governorate = "New Valley", Rate = 90, FreeShippingAbove = 0 },
            new ShippingRate { Id = 19, Governorate = "North Sinai", Rate = 75, FreeShippingAbove = 0 },
            new ShippingRate { Id = 20, Governorate = "Port Said", Rate = 55, FreeShippingAbove = 0 },
            new ShippingRate { Id = 21, Governorate = "Qalyubia", Rate = 40, FreeShippingAbove = 0 },
            new ShippingRate { Id = 22, Governorate = "Qena", Rate = 70, FreeShippingAbove = 0 },
            new ShippingRate { Id = 23, Governorate = "Red Sea", Rate = 80, FreeShippingAbove = 0 },
            new ShippingRate { Id = 24, Governorate = "Sharqia", Rate = 50, FreeShippingAbove = 0 },
            new ShippingRate { Id = 25, Governorate = "Sohag", Rate = 65, FreeShippingAbove = 0 },
            new ShippingRate { Id = 26, Governorate = "South Sinai", Rate = 80, FreeShippingAbove = 0 },
            new ShippingRate { Id = 27, Governorate = "Suez", Rate = 55, FreeShippingAbove = 0 }
        );
    }
}