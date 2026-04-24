using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Services;
using ZamaneStore.Modules.Analytics.Middleware;
using ZamaneStore.Modules.Shipping.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Services ───────────────────────────────────────────────────────────────

builder.Services.AddRazorPages(options =>
{
    // Protect admin pages
    // تم إيقاف الحماية مؤقتاً لتجنب خطأ الـ Authentication حتى يتم بناء صفحة تسجيل دخول
    // options.Conventions.AuthorizeFolder("/Admin");
});

// SQLite — lightweight, zero-config, perfect for 512MB RAM
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")
        ?? "Data Source=zamane.db"));

// Register application services
builder.Services.AddScoped<IShippingService, ShippingService>();
builder.Services.AddScoped<IImageService, ImageService>();

// In-memory session (for cart) — 20 min idle, no distributed cache needed
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// Response compression — significant bandwidth saving
builder.Services.AddResponseCompression(opts =>
{
    opts.EnableForHttps = true;
});

var app = builder.Build();

// ── Database: EnsureCreated ────────────────────────────────────────────────
// Creates schema + runs HasData seeds on first launch.
// No migrations needed — schema is always in sync with models.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();  // idempotent — safe to call on every startup
}

// ── Middleware Pipeline ────────────────────────────────────────────────────
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseResponseCompression();
app.UseHttpsRedirection();
app.UseStaticFiles(new StaticFileOptions
{
    // Cache static files for 7 days to reduce server load
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "public,max-age=604800";
    }
});

app.UseRouting();
app.UseSession();

// ↓ Analytics must come AFTER routing so Request.Path is resolved
app.UseAnalytics();

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();

app.Run();