using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Services;
using ZamaneStore.Modules.Analytics.Middleware;
using ZamaneStore.Modules.Shipping.Services;

var builder = WebApplication.CreateBuilder(args);

// ════════════════════════════════════════════════════════════════════════════
// SERVICE REGISTRATION
// ════════════════════════════════════════════════════════════════════════════

// ── Razor Pages ───────────────────────────────────────────────────────────
builder.Services.AddRazorPages(options =>
{
    // Lock the entire /Admin folder behind authentication
    options.Conventions.AuthorizeFolder("/Admin");
});

// ── EF Core + SQLite ──────────────────────────────────────────────────────
// SQLite saves ~80–150 MB RAM vs SQL Server (no separate DB process).
// To switch DB: replace UseSqlite with UseSqlServer / UseNpgsql — one line.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("Default")
        ?? "Data Source=zamane.db",
        sqlite => sqlite.CommandTimeout(30)));

// ── Application Services ──────────────────────────────────────────────────
builder.Services.AddScoped<IShippingService, ShippingService>();
builder.Services.AddScoped<IImageService, ImageService>();

// ── Session (In-Memory, no Redis needed) ─────────────────────────────────
// Cart is stored in session as JSON. 20-minute idle timeout.
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.Name = ".ZamaneStore.Session";
});

// ── Authentication (simple cookie auth for admin) ─────────────────────────
builder.Services.AddAuthentication("ZamaneAdminCookies")
    .AddCookie("ZamaneAdminCookies", options =>
    {
        options.LoginPath = "/Admin/Login";
        options.AccessDeniedPath = "/Admin/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.Cookie.Name = ".ZamaneStore.Admin";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
    });

builder.Services.AddAuthorization();

// ── Response Compression ──────────────────────────────────────────────────
builder.Services.AddResponseCompression(opts =>
{
    opts.EnableForHttps = true;
});

// ── Antiforgery ───────────────────────────────────────────────────────────
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = ".ZamaneStore.AF";
    options.Cookie.SameSite = SameSiteMode.Strict;
});

var app = builder.Build();

// ════════════════════════════════════════════════════════════════════════════
// DATABASE INITIALIZATION — EnsureCreated (no migrations)
// ════════════════════════════════════════════════════════════════════════════
// Creates zamane.db + all tables + seeds shipping rates on first run.
// Idempotent: safe to call on every startup — does nothing if DB exists.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

// ════════════════════════════════════════════════════════════════════════════
// MIDDLEWARE PIPELINE
// ════════════════════════════════════════════════════════════════════════════

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseResponseCompression();
app.UseHttpsRedirection();

// Static files — 7-day browser cache header for all assets
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "public,max-age=604800,immutable";
    }
});

app.UseRouting();
app.UseSession();

// Analytics AFTER routing so Request.Path is fully resolved.
// Must be BEFORE UseAuthentication so even unauthenticated hits are tracked.
app.UseAnalytics();

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();

app.Run();
