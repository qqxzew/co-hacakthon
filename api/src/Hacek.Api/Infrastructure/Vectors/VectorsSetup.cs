using Hacek.Api.Infrastructure.Admin;
using Hacek.Api.Infrastructure.Llm;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hacek.Api.Infrastructure.Vectors;

public static class VectorsSetup
{
    /// <summary>RAG: document source, chunk store (pgvector), in-memory index, search, and the background
    /// indexer. Idempotent. Needs AddHacekDatabase for pgvector; without it the in-memory index is used.</summary>
    public static IServiceCollection AddHacekVectors(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHacekLlm(configuration);
        if (services.Any(d => d.ServiceType == typeof(RagIndexer)))
            return services;

        services.TryAddSingleton<FileRagDocumentSource>();
        services.TryAddSingleton<IRagDocumentSource, DbRagDocumentSource>();
        services.TryAddSingleton<ChunkStore>();
        services.TryAddSingleton<InMemoryVectorIndex>();
        services.TryAddTransient<IVectorSearch, VectorSearch>();
        services.AddSingleton<RagIndexer>();
        services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<RagIndexer>());
        // Admin writes (IContentChanged → ContentChangedBroadcaster) trigger a debounced reindex.
        services.AddSingleton<IContentChangeObserver>(sp => sp.GetRequiredService<RagIndexer>());
        return services;
    }
}
