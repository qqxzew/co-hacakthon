using Hacek.Api.Features.Admin;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hacek.Api.Infrastructure.Admin;

public static class AdminSetup
{
    /// <summary>Admin API services. Idempotent (TryAdd), so calling it twice is harmless.
    /// Needs AddHacekOptions (AdminOptions), AddHacekDatabase (HacekDbContext) and an IClock.</summary>
    public static IServiceCollection AddAdmin(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddEnumerable(ServiceDescriptor.Transient<IStartupFilter, AdminTokenStartupFilter>());
        services.TryAddSingleton<IContentChanged, ContentChangedBroadcaster>();
        services.TryAddSingleton<IBrandCatalog>(sp => new BrandCatalog(
            configuration["Admin:BrandsFile"],
            sp.GetRequiredService<IHostEnvironment>().ContentRootPath,
            sp.GetRequiredService<ILogger<BrandCatalog>>()));
        services.TryAddScoped<ContentValidator>();
        return services;
    }
}
