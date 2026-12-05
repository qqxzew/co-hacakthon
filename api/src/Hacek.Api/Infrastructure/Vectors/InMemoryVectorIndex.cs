using System.Globalization;
using System.Text;

namespace Hacek.Api.Infrastructure.Vectors;

/// <summary>A retrieved chunk. Score: cosine similarity (vector search) or a keyword score (fallback,
/// <see cref="Keyword"/> = true; not comparable with cosine).</summary>
public sealed record RagHit(RagChunk Chunk, double Score, bool Keyword = false);

/// <summary>
/// The whole corpus in memory (a few hundred chunks × 2560 floats = a few MB). Always populated by the
/// indexer, so search keeps working when Postgres is down; when no embeddings exist yet (LLM down at
/// startup) a keyword search over the same chunks is the last fallback. Readers see an immutable snapshot.
/// </summary>
public sealed class InMemoryVectorIndex
{
    private sealed record Entry(RagChunk Chunk, float[]? Vector, HashSet<string> Terms);

    private volatile IReadOnlyList<Entry> _entries = [];

    public int Count => _entries.Count;
    public int EmbeddedCount => _entries.Count(e => e.Vector is not null);

    public IReadOnlySet<string> ArticleSlugs =>
        _entries.Where(e => e.Chunk.SourceKind == RagSourceKinds.Article).Select(e => e.Chunk.Source).ToHashSet(StringComparer.Ordinal);

    /// <summary>Replaces the corpus. <paramref name="vectors"/> maps chunk id → embedding (may be partial).</summary>
    public void Set(IReadOnlyList<RagChunk> chunks, IReadOnlyDictionary<string, float[]> vectors) =>
        _entries = [.. chunks.Select(c => new Entry(c, vectors.TryGetValue(c.Id, out var v) ? Normalize(v) : null, Terms(c.Text + " " + c.Title)))];

    public IReadOnlyList<RagHit> Search(float[] query, int k)
    {
        var q = Normalize(query);
        return [.. _entries
            .Where(e => e.Vector is not null && e.Vector.Length == q.Length)
            .Select(e => new RagHit(e.Chunk, Dot(e.Vector!, q)))
            .OrderByDescending(h => h.Score)
            .Take(k)];
    }

    /// <summary>Keyword overlap (terms ≥ 4 letters, diacritics folded); used only without a query embedding.</summary>
    public IReadOnlyList<RagHit> SearchKeywords(string query, int k)
    {
        var q = Terms(query);
        if (q.Count == 0)
            return [];
        return [.. _entries
            .Select(e => new RagHit(e.Chunk, e.Terms.Count(q.Contains) / Math.Sqrt(Math.Max(1, e.Terms.Count)), Keyword: true))
            .Where(h => h.Score > 0)
            .OrderByDescending(h => h.Score)
            .Take(k)];
    }

    public static float[] Normalize(float[] v)
    {
        double sum = 0;
        foreach (var x in v)
            sum += x * x;
        var norm = Math.Sqrt(sum);
        if (norm == 0)
            return v;
        var result = new float[v.Length];
        for (var i = 0; i < v.Length; i++)
            result[i] = (float)(v[i] / norm);
        return result;
    }

    private static double Dot(float[] a, float[] b)
    {
        double sum = 0;
        for (var i = 0; i < a.Length; i++)
            sum += a[i] * b[i];
        return sum;
    }

    public static HashSet<string> Terms(string text)
    {
        var folded = new StringBuilder(text.Length);
        foreach (var ch in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;
            folded.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
        }
        return folded.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length >= 4)
            .ToHashSet(StringComparer.Ordinal);
    }
}
