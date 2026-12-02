using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Cart;
using ZamaneStore.Infrastructure.Services;
using ZamaneStore.Modules.Shipping.Services;
using ZamaneStore.Services;

var builder = WebApplication.CreateBuilder(args);

// ════════════════════════════════════════════════════════════════════════════
// SERVICE REGISTRATION
// ════════════════════════════════════════════════════════════════════════════

// ── Razor Pages ───────────────────────────────────────────────────────────
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin");
});



// ── EF Core +──────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sql => sql.CommandTimeout(30)));

// ── Application Services ──────────────────────────────────────────────────
builder.Services.AddScoped<IShippingService, ShippingService>();
builder.Services.AddScoped<IImageService, ImageService>();
builder.Services.AddScoped<ZamaneStore.Modules.Catalog.Services.IProductService,
                     ZamaneStore.Modules.Catalog.Services.ProductService>();
builder.Services.AddScoped<ZamaneStore.Modules.Analytics.Services.IAnalyticsService,
                     ZamaneStore.Modules.Analytics.Services.AnalyticsService>();
builder.Services.AddScoped<ZamaneStore.Modules.Orders.Services.DealService>();
builder.Services.AddScoped<ZamaneStore.Modules.Orders.Services.DiscountService>();
// 

builder.Services.AddHttpClient<NtfyService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddHttpClient<ZamaneStore.Services.UmamiService>();


// ── Session ──────────────────────────────────────────────────────────────
builder.Services.AddDistributedMemoryCache();
builder.Services.AddMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.Name = ".ZamaneStore.Session";
});
builder.Services.AddHttpContextAccessor(); // ← أضف ده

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
/*
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    // db.Database.Migrate(); // لا تستخدمها في الـ Production
}
*/

// ════════════════════════════════════════════════════════════════════════════
// MIDDLEWARE PIPELINE
// ════════════════════════════════════════════════════════════════════════════
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}  // ← الـ } دي مكانها هنا

app.UseResponseCompression();
app.UseHttpsRedirection();

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    context.Response.Headers["Content-Security-Policy"] =
"default-src 'self'; " +
"script-src 'self' 'unsafe-inline' cdn.jsdelivr.net cdnjs.cloudflare.com cloud.umami.is https://umamizamanestore.premiumasp.net connect.facebook.net; " +
"style-src 'self' 'unsafe-inline' cdn.jsdelivr.net cdnjs.cloudflare.com fonts.googleapis.com; " +
"font-src 'self' fonts.gstatic.com cdn.jsdelivr.net cdnjs.cloudflare.com; " +
"img-src 'self' data: zamane25.myshopify.com www.facebook.com; " +
"connect-src 'self' https://umamizamanestore.premiumasp.net https://zamane-demo-analytics.vercel.app cloud.umami.is eu.umami.is gateway.umami.is www.facebook.com https://www.facebook.com;";
    await next();
});

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "public,max-age=604800,immutable";
    }
});

app.UseRouting();
app.UseSession();
var accessor = app.Services.GetRequiredService<IHttpContextAccessor>();
CartSessionHelper.Initialize(accessor);

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();

app.Run();