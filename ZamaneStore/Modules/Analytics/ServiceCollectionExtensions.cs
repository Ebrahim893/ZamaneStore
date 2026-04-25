using Microsoft.Extensions.DependencyInjection;
using ZamaneStore.Modules.Analytics.Services;

namespace ZamaneStore.Modules.Analytics;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAnalyticsModule(this IServiceCollection services)
    {
        // هنا بتسجل كل الـ Services الخاصة بالـ Analytics
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<AnalyticsAggregationService>();
        services.AddScoped<PageNameResolver>();

        return services;
    }
}