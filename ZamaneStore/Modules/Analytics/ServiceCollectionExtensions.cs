using Microsoft.Extensions.DependencyInjection;
using ZamaneStore.Modules.Analytics.Services;

namespace ZamaneStore.Modules.Analytics;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAnalyticsModule(this IServiceCollection services)
    {
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<PageNameResolver>();

        // ── BUG FIX: AnalyticsAggregationService was registered as AddScoped,
        //    which means it was NEVER run as a background job. It must be
        //    registered with AddHostedService so ASP.NET Core runs it as a
        //    long-lived background service on app startup.
        //    This is what was causing: Product data empty, Daily snapshots empty.
        services.AddHostedService<AnalyticsAggregationService>();

        // ── GeoIP: register the HttpClient named "GeoIp" + the service ────
        services.AddHttpClient("GeoIp", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5); // never block a request long
        });
        services.AddSingleton<IGeoIpService, GeoIpService>();

        return services;
    }
}