using Microsoft.EntityFrameworkCore;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Catalog.Models;
using ZamaneStore.Modules.Orders.Models;
using ZamaneStore.Modules.Shipping.Models;

namespace ZamaneStore.Data;

/// <summary>
/// Single EF Core DbContext for the entire ZamaneStore application.
/// Schema is managed via db.Database.EnsureCreated() — no migrations.
/// Seeding (shipping rates) is handled in OnModelCreating via HasData().
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // ── DbSets ────────────────────────────────────────────────────────────
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<ShippingRate> ShippingRates => Set<ShippingRate>();
    public DbSet<AnalyticsLog> AnalyticsLogs => Set<AnalyticsLog>();
    public DbSet<Category> Categories => Set<Category>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── Product ───────────────────────────────────────────────────────
        modelBuilder.Entity<Product>(e =>
        {
            // Fast active-product catalog queries
            e.HasIndex(p => p.IsActive);

            // Fast name search / admin listing
            e.HasIndex(p => p.Name);

            // Relationship: Product -> Category
            e.HasOne(p => p.Category)
             .WithMany(c => c.Products)
             .HasForeignKey(p => p.CategoryId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── Category ───────────────────────────────────────────────────────
        modelBuilder.Entity<Category>(e =>
        {
            e.HasIndex(c => c.Name).IsUnique();
        });

        // ── Order ─────────────────────────────────────────────────────────
        modelBuilder.Entity<Order>(e =>
        {
            // Admin order listing sorted by date
            e.HasIndex(o => o.CreatedAt);

            // Filter orders by status (Pending, Confirmed, etc.)
            e.HasIndex(o => o.Status);

            // Relationship: Order → Customer
            e.HasOne(o => o.Customer)
             .WithMany(c => c.Orders)
             .HasForeignKey(o => o.CustomerId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── OrderItem ─────────────────────────────────────────────────────
        modelBuilder.Entity<OrderItem>(e =>
        {
            // Relationship: OrderItem → Order
            e.HasOne(oi => oi.Order)
             .WithMany(o => o.Items)
             .HasForeignKey(oi => oi.OrderId)
             .OnDelete(DeleteBehavior.Cascade);

            // Relationship: OrderItem → Product
            e.HasOne(oi => oi.Product)
             .WithMany(p => p.OrderItems)
             .HasForeignKey(oi => oi.ProductId)
             .OnDelete(DeleteBehavior.Restrict);

            // Ignore the computed LineTotal
            e.Ignore(oi => oi.LineTotal);
        });

        // ── ShippingRate ──────────────────────────────────────────────────
        modelBuilder.Entity<ShippingRate>(e =>
        {
            e.HasIndex(s => s.Governorate).IsUnique();
        });

        // ── AnalyticsLog ──────────────────────────────────────────────────
        modelBuilder.Entity<AnalyticsLog>(e =>
        {
            e.HasIndex(a => a.Timestamp);
            e.HasIndex(a => a.EventType);
            e.HasIndex(a => a.Path);
        });

        // ── Seed Data: All 27 Egyptian Governorates ───────────────────────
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