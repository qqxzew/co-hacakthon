using Hacek.Api.Infrastructure.Llm;

namespace Hacek.Api.Infrastructure.Vectors;

public interface IVectorSearch
{
    /// <summary>Top-k chunks for the query (cosine). Never throws for infrastructure problems: pgvector →
    /// in-memory index → keyword search. Returns an empty list when nothing is indexed.</summary>
    Task<IReadOnlyList<RagHit>> SearchAsync(string query, int k, CancellationToken ct);

    /// <summary>Slugs of the indexed articles (to validate model-cited <c>articleSlug</c>s).</summary>
    IReadOnlySet<string> ArticleSlugs { get; }
}

/// <summary>Embeds the query once, then searches pgvector when the store is active, else the in-memory index.
/// The query is user content: it goes to the embedding model only (synthetic/demo data in the hackathon
/// setup) and is never logged.</summary>
public sealed class VectorSearch(
    ILlmClient llm,
    ChunkStore store,
    InMemoryVectorIndex index,
    ILogger<VectorSearch> logger) : IVectorSearch
{
    public const int DefaultTopK = 6;
    /// <summary>Queries are trimmed to keep embedding calls small.</summary>
    public const int MaxQueryChars = 2000;

    public IReadOnlySet<string> ArticleSlugs => index.ArticleSlugs;

    public async Task<IReadOnlyList<RagHit>> SearchAsync(string query, int k, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query) || index.Count == 0 && !store.Active)
            return [];
        if (query.Length > MaxQueryChars)
            query = query[..MaxQueryChars];

        float[]? vector = null;
        if (llm.IsAvailableFor(LlmCircuitKind.Embedding))
        {
            try
            {
                vector = (await llm.EmbedAsync([query], ct))[0];
            }
            catch (LlmUnavailableException)
            {
                logger.LogInformation("RAG: query embedding failed; keyword fallback");
            }
        }
        if (vector is null)
            return index.SearchKeywords(query, k);

        if (store.Active)
        {
            try
            {
                return await store.SearchAsync(vector, k, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogWarning("RAG: pgvector search failed ({ErrorType}); in-memory fallback", ex.GetType().Name);
            }
        }
        var hits = index.Search(vector, k);
        return hits.Count > 0 ? hits : index.SearchKeywords(query, k);
    }
}
