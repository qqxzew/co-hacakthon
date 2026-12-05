using Hacek.Api.Infrastructure.Config;
using Hacek.Database;
using Hacek.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace Hacek.Api.Infrastructure.Vectors;

/// <summary>
/// pgvector persistence for chunks (table <c>chunks</c>, exact cosine search). Every method throws on any
/// database problem (unreachable, table missing, Chunk not yet in the EF model); callers fall back to
/// <see cref="InMemoryVectorIndex"/>. <see cref="Active"/> is set by the indexer once the table is known good.
/// </summary>
public sealed class ChunkStore(IOptions<DatabaseOptions> options, ILoggerFactory loggerFactory)
{
    private volatile bool _active;

    public bool Active
    {
        get => _active;
        internal set => _active = value;
    }

    public sealed record Stored(string Hash, float[]? Embedding);

    public async Task<Dictionary<string, Stored>> LoadAsync(CancellationToken ct)
    {
        await using var db = CreateContext();
        var rows = await db.Set<Chunk>().AsNoTracking()
            .Select(c => new { c.Id, c.Hash, c.Embedding })
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.Id, r => new Stored(r.Hash, r.Embedding?.ToArray()), StringComparer.Ordinal);
    }

    /// <summary>Upserts changed chunks and deletes chunks whose id no longer exists in the corpus.</summary>
    public async Task SaveAsync(IReadOnlyList<(RagChunk Chunk, float[] Embedding)> changed, IReadOnlyCollection<string> allIds,
        DateTimeOffset now, CancellationToken ct)
    {
        await using var db = CreateContext();
        var set = db.Set<Chunk>();
        var ids = changed.Select(c => c.Chunk.Id).ToList();
        var existing = await set.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, StringComparer.Ordinal, ct);
        foreach (var (chunk, embedding) in changed)
        {
            if (!existing.TryGetValue(chunk.Id, out var row))
            {
                row = new Chunk
                {
                    Id = chunk.Id, Source = chunk.Source, SourceKind = chunk.SourceKind,
                    Title = chunk.Title, Text = chunk.Text, Hash = chunk.Hash,
                };
                set.Add(row);
            }
            row.Source = chunk.Source;
            row.SourceKind = chunk.SourceKind;
            row.Title = Truncate(chunk.Title, 256);
            row.Text = chunk.Text;
            row.Hash = chunk.Hash;
            row.Embedding = new Vector(embedding);
            row.UpdatedAt = now;
        }
        var keep = allIds.ToList();
        await db.SaveChangesAsync(ct);
        await set.Where(c => !keep.Contains(c.Id)).ExecuteDeleteAsync(ct);
    }

    public async Task<IReadOnlyList<RagHit>> SearchAsync(float[] query, int k, CancellationToken ct)
    {
        await using var db = CreateContext();
        var vector = new Vector(query);
        var rows = await db.Set<Chunk>().AsNoTracking()
            .Where(c => c.Embedding != null)
            .OrderBy(c => c.Embedding!.CosineDistance(vector))
            .Select(c => new { c.Id, c.Source, c.SourceKind, c.Title, c.Text, c.Hash, Distance = c.Embedding!.CosineDistance(vector) })
            .Take(k)
            .ToListAsync(ct);
        return [.. rows.Select(r => new RagHit(new RagChunk(r.Id, r.Source, r.SourceKind, r.Title, r.Text, r.Hash), 1 - r.Distance))];
    }

    /// <summary>Own short-lived context (same provider setup as DI via HacekDbContext.Configure). An unreachable
    /// database is an expected state here (in-memory fallback), so EF's error logs for it are Debug; the outcome
    /// is logged once by the indexer / search.</summary>
    internal HacekDbContext CreateContext()
    {
        if (string.IsNullOrWhiteSpace(options.Value.ConnectionString))
            throw new InvalidOperationException("No content database configured.");
        var builder = new DbContextOptionsBuilder<HacekDbContext>();
        HacekDbContext.Configure(builder, options.Value.ConnectionString)
            .UseLoggerFactory(loggerFactory)
            .ConfigureWarnings(w => w.Log(
                (CoreEventId.QueryIterationFailed, LogLevel.Debug),
                (CoreEventId.SaveChangesFailed, LogLevel.Debug),
                (RelationalEventId.CommandError, LogLevel.Debug),
                (RelationalEventId.ConnectionError, LogLevel.Debug)));
        return new HacekDbContext(builder.Options);
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}
