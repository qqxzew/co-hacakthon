using Pgvector;

namespace Hacek.Database.Entities;

/// <summary>A RAG chunk of our own content (an article or docs/research.md) with its embedding.
/// Content only: never a user message, screenshot or question.</summary>
public sealed class Chunk
{
    /// <summary>Embedding size of qwen3-embedding-4b (verified from a live response). The column is
    /// <c>vector(2560)</c>; a different model needs a new migration and config <c>Llm:EmbeddingDim</c>.
    /// Exact search only: pgvector's HNSW/IVFFlat indexes stop at 2000 dimensions, and the corpus is small.</summary>
    public const int EmbeddingDimensions = 2560;

    /// <summary><c>{source}#{index}</c>, e.g. <c>kuryr-na-bazaru#0</c>, <c>research#2</c>.</summary>
    public required string Id { get; set; }
    /// <summary>Article slug, or <c>research</c>.</summary>
    public required string Source { get; set; }
    /// <summary><c>article</c> | <c>research</c>.</summary>
    public required string SourceKind { get; set; }
    public required string Title { get; set; }
    public required string Text { get; set; }
    /// <summary>SHA-256 of model + text; a chunk is re-embedded only when this changes.</summary>
    public required string Hash { get; set; }
    public Vector? Embedding { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
