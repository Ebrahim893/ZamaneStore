using Microsoft.EntityFrameworkCore;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Catalog.Models;
using ZamaneStore.Modules.Orders.Models;
using ZamaneStore.Modules.Shipping.Models;
using ZamaneStore.Modules.Subscribers.Models;
using ZamaneStore.Modules.Settings.Models;

namespace ZamaneStore.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // ── Catalog ───────────────────────────────────────────────────────────
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>(); // ← جديد

    // ── Orders ────────────────────────────────────────────────────────────
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<PromoCode> PromoCodes => Set<PromoCode>();
    // ── Deals ─────────────────────────────────────────────────────────────
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<DealScope> DealScopes => Set<DealScope>();
    // ── Discounts ─────────────────────────────────────────────────────────
    public DbSet<Discount> Discounts => Set<Discount>();
    public DbSet<DiscountScope> DiscountScopes => Set<DiscountScope>();

    // ── Shipping ──────────────────────────────────────────────────────────
    public DbSet<ShippingRate> ShippingRates => Set<ShippingRate>();
    // ── Subscribers ───────────────────────────────────────────────────────
    public DbSet<Subscriber> Subscribers => Set<Subscriber>();

    // ── Settings ───────────────────────────────────────────────────────
    public DbSet<StoreSetting> StoreSettings => Set<StoreSetting>();

    // ── Analytics ─────────────────────────────────────────────────────────
    public DbSet<AnalyticsSession> AnalyticsSessions => Set<AnalyticsSession>();
    public DbSet<AnalyticsEvent> AnalyticsEvents => Set<AnalyticsEvent>();
    public DbSet<AnalyticsDailySnapshot> AnalyticsDailySnapshots => Set<AnalyticsDailySnapshot>();
    public DbSet<AnalyticsProductStats> AnalyticsProductStats => Set<AnalyticsProductStats>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── Product ───────────────────────────────────────────────────────
        modelBuilder.Entity<Product>(e =>
        {
            e.HasIndex(p => p.IsActive);
            e.HasIndex(p => p.Name);
            e.HasOne(p => p.Category)
             .WithMany(c => c.Products)
             .HasForeignKey(p => p.CategoryId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── ProductImage ──────────────────────────────────────────────────
        modelBuilder.Entity<ProductImage>(e =>
        {
            e.HasOne(pi => pi.Product)
             .WithMany(p => p.Images)
             .HasForeignKey(pi => pi.ProductId)
             .OnDelete(DeleteBehavior.Cascade); // لو حذفنا المنتج، الصور تتحذف معاه

            e.HasIndex(pi => pi.ProductId);
            e.HasIndex(pi => new { pi.ProductId, pi.SortOrder });
        });

        // ── Category ──────────────────────────────────────────────────────
        modelBuilder.Entity<Category>(e =>
        {
            e.HasIndex(c => c.Name).IsUnique();
        });

        // ── Order ─────────────────────────────────────────────────────────
        modelBuilder.Entity<Order>(e =>
        {
            e.HasIndex(o => o.CreatedAt);
            e.HasIndex(o => o.Status);
            e.HasOne(o => o.Customer)
             .WithMany(c => c.Orders)
             .HasForeignKey(o => o.CustomerId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── OrderItem ─────────────────────────────────────────────────────
        modelBuilder.Entity<OrderItem>(e =>
        {
            e.HasOne(oi => oi.Order)
             .WithMany(o => o.Items)
             .HasForeignKey(oi => oi.OrderId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(oi => oi.Product)
             .WithMany(p => p.OrderItems)
             .HasForeignKey(oi => oi.ProductId)
             .OnDelete(DeleteBehavior.Restrict);

            e.Ignore(oi => oi.LineTotal);
        });
        // ── PromoCode ─────────────────────────────────────────────────────────
        modelBuilder.Entity<PromoCode>(e =>
        {
            e.HasIndex(p => p.Code).IsUnique();
            e.HasMany(p => p.Orders)
             .WithOne(o => o.PromoCode)
             .HasForeignKey(o => o.PromoCodeId)
             .OnDelete(DeleteBehavior.SetNull);
        });
        // ── Deal ─────────────────────────────────────────────────────────────
        modelBuilder.Entity<Deal>(e =>
        {
            e.HasIndex(d => d.IsActive);
            e.HasMany(d => d.Scopes)
             .WithOne(s => s.Deal)
             .HasForeignKey(s => s.DealId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasMany(d => d.Orders)
             .WithOne(o => o.Deal)
             .HasForeignKey(o => o.DealId)
             .OnDelete(DeleteBehavior.SetNull);
        });

        // ── DealScope ─────────────────────────────────────────────────────────
        modelBuilder.Entity<DealScope>(e =>
        {
            e.HasIndex(s => new { s.DealId, s.ScopeType });
        });
        // ── Discount ──────────────────────────────────────────────────────────
        modelBuilder.Entity<Discount>(e =>
        {
            e.HasIndex(d => d.IsActive);
            e.HasMany(d => d.Scopes)
             .WithOne(s => s.Discount)
             .HasForeignKey(s => s.DiscountId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DiscountScope>(e =>
        {
            e.HasIndex(s => new { s.DiscountId, s.ScopeType });
        });
        // ── ShippingRate ──────────────────────────────────────────────────
        modelBuilder.Entity<ShippingRate>(e =>
        {
            e.HasIndex(s => s.Governorate).IsUnique();
        });
        // ── Subscriber ────────────────────────────────────────────────────────
        modelBuilder.Entity<Subscriber>(e =>
        {
            e.HasIndex(s => s.Email).IsUnique();
        });
        // ── Settings ────────────────────────────────────────────────────────
        modelBuilder.Entity<StoreSetting>(e =>
        {
            e.HasIndex(s => s.Key).IsUnique();
            e.HasData(
                new StoreSetting { Id = 1, Key = "PrivacyPolicy", Value = DefaultSettings.PrivacyPolicy },
                new StoreSetting { Id = 2, Key = "ReturnPolicy", Value = DefaultSettings.ReturnPolicy },
                new StoreSetting { Id = 3, Key = "ShippingPolicy", Value = DefaultSettings.ShippingPolicy },
                new StoreSetting { Id = 4, Key = "ContactInfo", Value = DefaultSettings.ContactInfo },
                new StoreSetting { Id = 5, Key = "MarqueeText", Value = DefaultSettings.MarqueeText }
            );
        });

        // ── AnalyticsSession ──────────────────────────────────────────────
        modelBuilder.Entity<AnalyticsSession>(e =>
        {
            e.ToTable("AnalyticsSessions");
            e.HasIndex(s => s.SessionId).IsUnique();
            e.HasIndex(s => s.FirstSeenAt);
            e.HasIndex(s => s.DeviceType);
        });

        // ── AnalyticsEvent ────────────────────────────────────────────────
        modelBuilder.Entity<AnalyticsEvent>(e =>
        {
            e.ToTable("AnalyticsEvents");
            e.HasIndex(ev => ev.IdempotencyKey).IsUnique();
            e.HasIndex(ev => ev.SessionId);
            e.HasIndex(ev => ev.EventType);
            e.HasIndex(ev => ev.Timestamp);
            e.HasIndex(ev => ev.ProductId);
            e.HasIndex(ev => new { ev.EventType, ev.Timestamp });
            e.HasOne(ev => ev.Session)
             .WithMany(s => s.Events)
             .HasForeignKey(ev => ev.SessionId)
             .HasPrincipalKey(s => s.SessionId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── AnalyticsDailySnapshot ────────────────────────────────────────
        modelBuilder.Entity<AnalyticsDailySnapshot>(e =>
        {
            e.ToTable("AnalyticsDailySnapshots");
            e.HasIndex(s => s.SnapshotDate).IsUnique();
        });

        // ── AnalyticsProductStats ─────────────────────────────────────────
        modelBuilder.Entity<AnalyticsProductStats>(e =>
        {
            e.ToTable("AnalyticsProductStats");
            e.HasIndex(s => new { s.SnapshotDate, s.ProductId }).IsUnique();
            e.HasIndex(s => s.ProductId);
        });

        // ── Seed: Egyptian Governorate Shipping Rates ─────────────────────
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