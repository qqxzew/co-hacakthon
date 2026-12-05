// Owner: content. Called by Program.cs (integrator).

using Hacek.Api.Infrastructure.Admin;
using Hacek.Api.Infrastructure.Time;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Content;

public static class ContentSetup
{
    /// <summary>Binds ContentOptions; registers JsonContentCatalog, DbContentCatalog, IContentCatalog =
    /// FallbackContentCatalog (singletons) and the ContentSeeder hosted service (it does nothing unless
    /// Content:Seed). Registers a content-change observer so admin writes drop the content cache.
    /// Needs AddHacekDatabase (HacekDbContext, MigrationState).</summary>
    public static IServiceCollection AddHacekContent(this IServiceCollection services)
    {
        services.AddOptions<ContentOptions>()
            .BindConfiguration(ContentOptions.Section)
            .Validate(o => o.CacheSeconds >= 0, "Content:CacheSeconds must be >= 0.")
            .Validate(o => o.DbTimeoutMs > 0, "Content:DbTimeoutMs must be > 0.")
            .ValidateOnStart();

        services.TryAddSingleton<IClock, SystemClock>();
        services.TryAddSingleton(sp => new JsonContentCatalog(
            JsonContentCatalog.ResolveDirectory(sp.GetRequiredService<IOptions<ContentOptions>>().Value),
            sp.GetRequiredService<ILogger<JsonContentCatalog>>(),
            sp.GetRequiredService<IClock>()));
        services.TryAddSingleton(sp => new DbContentCatalog(
            sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetRequiredService<JsonContentCatalog>(),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<DbContentCatalog>>()));
        services.TryAddSingleton(sp => new FallbackContentCatalog(
            sp.GetRequiredService<DbContentCatalog>(),
            sp.GetRequiredService<JsonContentCatalog>(),
            sp.GetRequiredService<IOptions<ContentOptions>>(),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<FallbackContentCatalog>>()));
        services.TryAddSingleton<IContentCatalog>(sp => sp.GetRequiredService<FallbackContentCatalog>());

        // An observer, not the IContentChanged itself: the broadcaster fans one admin write out to every
        // observer (this cache and the RAG indexer). Replacing it would silently stop the RAG reindex.
        services.TryAddSingleton<IContentChanged, ContentChangedBroadcaster>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IContentChangeObserver, CatalogContentChanged>());

        services.AddHostedService<ContentSeeder>();
        return services;
    }
}

/// <summary>Admin writes (create, update, approve) drop the content cache; running rooms keep their snapshot.</summary>
internal sealed class CatalogContentChanged(IContentCatalog catalog) : IContentChangeObserver
{
    public void OnContentChanged() => catalog.Invalidate();
}
