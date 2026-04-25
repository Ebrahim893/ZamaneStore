using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Services;
using ZamaneStore.Modules.Analytics; // ضفنا ده
using ZamaneStore.Modules.Analytics.Middleware;
using ZamaneStore.Modules.Shipping.Services;

var builder = WebApplication.CreateBuilder(args);

// ════════════════════════════════════════════════════════════════════════════
// SERVICE REGISTRATION
// ════════════════════════════════════════════════════════════════════════════

// ── Razor Pages ───────────────────────────────────────────────────────────
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin");
});

// ── Analytics Module (السطر الجديد) ───────────────────────────────────────
builder.Services.AddAnalyticsModule();

// ── EF Core + SQLite ──────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("Default")
        ?? "Data Source=zamane.db",
        sqlite => sqlite.CommandTimeout(30)));

// ── Application Services ──────────────────────────────────────────────────
builder.Services.AddScoped<IShippingService, ShippingService>();
builder.Services.AddScoped<IImageService, ImageService>();

// ── Session ──────────────────────────────────────────────────────────────
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.Name = ".ZamaneStore.Session";
});

// ── Authentication ────────────────────────────────────────────────────────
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
// DATABASE INITIALIZATION
// ════════════════════════════════════════════════════════════════════════════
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

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "public,max-age=604800,immutable";
    }
});

app.UseRouting();
app.UseSession();

app.UseAnalytics(); // الميدل وير ده بيستخدم الـ IAnalyticsService داخلياً
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();

app.Run();