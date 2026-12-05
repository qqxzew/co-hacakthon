using System.Threading.Channels;
using Hacek.Api.Infrastructure.Admin;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Llm;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Vectors;

/// <summary>
/// Indexes our content at startup, in the background (never blocks startup or readiness), and again after
/// every admin content change (<see cref="IContentChangeObserver"/>, debounced): load documents → chunk →
/// reuse embeddings whose hash is unchanged (pgvector rows or the previous pass in memory) → embed only
/// new/changed chunks (batches of 16) → upsert into pgvector and fill the in-memory index. Without a database
/// it embeds into memory only. When the embedding model is down it retries with backoff (30 s … 5 min);
/// meanwhile search uses keywords.
/// </summary>
public sealed class RagIndexer(
    IRagDocumentSource source,
    ILlmClient llm,
    ChunkStore store,
    InMemoryVectorIndex index,
    IOptions<LlmRuntimeOptions> runtime,
    IServiceProvider services,
    TimeProvider time,
    ILogger<RagIndexer> logger) : BackgroundService, IContentChangeObserver
{
    public const int BatchSize = 16;
    private static readonly TimeSpan MigrationWait = TimeSpan.FromSeconds(90);
    /// <summary>Several admin writes in a row (edit + approve) trigger one reindex.</summary>
    public static readonly TimeSpan ReindexDebounce = TimeSpan.FromSeconds(2);

    private readonly Channel<bool> _reindex = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropWrite,
        SingleReader = true,
    });

    /// <summary>Embeddings of the last pass by chunk hash, so a reindex without pgvector doesn't re-embed everything.</summary>
    private Dictionary<string, float[]> _byHash = new(StringComparer.Ordinal);

    /// <summary>Count of finished passes (tests, diagnostics).</summary>
    public int Passes => Volatile.Read(ref _passes);
    private int _passes;

    /// <summary>Queues a reindex (non-blocking; at most one pending).</summary>
    public void OnContentChanged() => _reindex.Writer.TryWrite(true);

    /// <summary>Completes when the first indexing pass finished (tests, diagnostics).</summary>
    public Task FirstPass => _firstPass.Task;
    private readonly TaskCompletionSource _firstPass = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        await RunSafeAsync(stoppingToken);
        _firstPass.TrySetResult();
        try
        {
            while (await _reindex.Reader.WaitToReadAsync(stoppingToken))
            {
                await Task.Delay(ReindexDebounce, time, stoppingToken);
                while (_reindex.Reader.TryRead(out _))
                {
                }
                logger.LogInformation("RAG: content changed; reindexing");
                await RunSafeAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RunSafeAsync(CancellationToken ct)
    {
        try
        {
            await RunAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            // Type only: no content or connection details in logs.
            logger.LogError("RAG indexing failed ({ErrorType})", ex.GetType().Name);
        }
        finally
        {
            Interlocked.Increment(ref _passes);
        }
    }

    internal async Task RunAsync(CancellationToken ct)
    {
        var documents = await source.LoadAsync(ct);
        var chunks = documents.SelectMany(d => Chunker.Chunk(d, llm.EmbeddingModel)).ToList();
        var vectors = new Dictionary<string, float[]>(StringComparer.Ordinal);
        var previous = _byHash;
        foreach (var chunk in chunks)
            if (previous.TryGetValue(chunk.Hash, out var v))
                vectors[chunk.Id] = v;
        index.Set(chunks, vectors); // keyword search (and unchanged vectors) work right away

        if (await WaitForMigrationsAsync(ct))
        {
            // The document source may have fallen back to seed files while the schema wasn't ready.
            documents = await source.LoadAsync(ct);
            chunks = documents.SelectMany(d => Chunker.Chunk(d, llm.EmbeddingModel)).ToList();
            vectors.Clear();
            foreach (var chunk in chunks)
                if (previous.TryGetValue(chunk.Hash, out var v))
                    vectors[chunk.Id] = v;
            index.Set(chunks, vectors);
        }

        var stored = await TryLoadStoredAsync(ct);
        var dim = runtime.Value.EmbeddingDim;
        if (stored is not null)
            foreach (var chunk in chunks)
                if (!vectors.ContainsKey(chunk.Id) && stored.TryGetValue(chunk.Id, out var s) && s.Hash == chunk.Hash && s.Embedding?.Length == dim)
                    vectors[chunk.Id] = s.Embedding;

        var pending = chunks.Where(c => !vectors.ContainsKey(c.Id)).ToList();
        logger.LogInformation("RAG: {Chunks} chunks, {Reused} reused, {Pending} to embed, store {Store}",
            chunks.Count, vectors.Count, pending.Count, stored is null ? "unavailable" : "ok");

        var changed = new List<(RagChunk, float[])>();
        if (stored is not null)
            // Reused from the previous pass but missing or stale in pgvector (e.g. the DB was down then).
            foreach (var chunk in chunks)
                if (vectors.TryGetValue(chunk.Id, out var v) && v.Length == dim
                    && !(stored.TryGetValue(chunk.Id, out var s) && s.Hash == chunk.Hash))
                    changed.Add((chunk, v));
        var dimensionOk = true;
        for (var i = 0; i < pending.Count; i += BatchSize)
        {
            var batch = pending.Skip(i).Take(BatchSize).ToList();
            var embeddings = await EmbedWithRetryAsync([.. batch.Select(c => c.Text)], ct);
            for (var j = 0; j < batch.Count; j++)
            {
                if (embeddings[j].Length != dim && dimensionOk)
                {
                    dimensionOk = false;
                    logger.LogWarning("RAG: embedding size {Actual} differs from Llm:EmbeddingDim {Expected}; pgvector disabled, in-memory only",
                        embeddings[j].Length, dim);
                }
                vectors[batch[j].Id] = embeddings[j];
                changed.Add((batch[j], embeddings[j]));
            }
            index.Set(chunks, vectors);
        }
        index.Set(chunks, vectors);
        _byHash = chunks.Where(c => vectors.ContainsKey(c.Id))
            .GroupBy(c => c.Hash, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => vectors[g.First().Id], StringComparer.Ordinal);

        if (stored is not null && dimensionOk)
        {
            try
            {
                await store.SaveAsync(changed, [.. chunks.Select(c => c.Id)], time.GetUtcNow(), ct);
                store.Active = true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                store.Active = false;
                logger.LogWarning("RAG: saving chunks failed ({ErrorType}); in-memory only", ex.GetType().Name);
            }
        }
        logger.LogInformation("RAG: index ready ({Embedded}/{Chunks} embedded, pgvector {Store})",
            index.EmbeddedCount, chunks.Count, store.Active ? "on" : "off");
    }

    /// <summary>Gives a fresh database time to migrate (the chunks table comes from a migration).
    /// True when it had to wait.</summary>
    private async Task<bool> WaitForMigrationsAsync(CancellationToken ct)
    {
        var migrations = services.GetService<MigrationState>();
        var waited = TimeSpan.Zero;
        while (migrations is { Ready: false } && waited < MigrationWait)
        {
            await Task.Delay(TimeSpan.FromSeconds(2), time, ct);
            waited += TimeSpan.FromSeconds(2);
        }
        return waited > TimeSpan.Zero;
    }

    private async Task<Dictionary<string, ChunkStore.Stored>?> TryLoadStoredAsync(CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            return await store.LoadAsync(timeout.Token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogInformation("RAG: chunk store unavailable ({ErrorType}); in-memory index only", ex.GetType().Name);
            return null;
        }
    }

    private async Task<IReadOnlyList<float[]>> EmbedWithRetryAsync(IReadOnlyList<string> texts, CancellationToken ct)
    {
        var delay = TimeSpan.FromSeconds(30);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await llm.EmbedAsync(texts, ct);
            }
            catch (LlmUnavailableException ex)
            {
                if (attempt == 1)
                    logger.LogInformation("RAG: embeddings unavailable ({Reason}); retrying in the background", ex.RateLimited ? "rate limited" : "unavailable");
                await Task.Delay(delay, time, ct);
                delay = TimeSpan.FromSeconds(Math.Min(300, delay.TotalSeconds * 2));
            }
        }
    }
}
