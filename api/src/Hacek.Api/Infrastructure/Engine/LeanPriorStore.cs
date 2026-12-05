// Owner: engine. The LEAN prior: expert seed + anonymous class aggregates of past lessons (Postgres).

using System.Text.Json;
using System.Threading.Channels;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Time;
using Hacek.Database;
using Hacek.Database.Entities;
using Hacek.Engine.Lean;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Engine;

public static class LeanPriorSetup
{
    /// <summary>LeanPriorStore as ILeanPriorSource and as a hosted service (loads, writes, refreshes).</summary>
    public static IServiceCollection AddHacekLeanPriors(this IServiceCollection services)
    {
        services.AddSingleton<LeanPriorStore>();
        services.AddSingleton<ILeanPriorSource>(sp => sp.GetRequiredService<LeanPriorStore>());
        services.AddHostedService(sp => sp.GetRequiredService<LeanPriorStore>());
        return services;
    }
}

/// <summary>
/// Holds the current <see cref="LeanPrior"/> in memory (reads never touch the database). <see cref="Record"/> adds a
/// lesson at once and queues the row; the background loop writes queued rows, and every
/// <see cref="RefreshInterval"/> reloads the newest <see cref="MaxLessons"/> rows so replicas see each other's lessons.
/// Without a connection string, or while the database is down, it keeps working from memory.
/// Rows hold class aggregates only (≥ 10 players, rounded, no ids); logs carry counts only.
/// </summary>
public sealed class LeanPriorStore(
    IServiceScopeFactory scopes,
    IOptions<DatabaseOptions> database,
    MigrationState migrations,
    IClock clock,
    ILogger<LeanPriorStore> logger) : BackgroundService, ILeanPriorSource
{
    public const int MaxLessons = 500;
    internal static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(10);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Channel<LeanLessonAggregate> _queue = Channel.CreateUnbounded<LeanLessonAggregate>();
    private readonly Lock _gate = new();
    private List<LeanLessonAggregate> _stored = [];
    private readonly List<LeanLessonAggregate> _pending = [];
    private LeanPrior _current = LeanPrior.Expert;

    public LeanPrior Current
    {
        get
        {
            lock (_gate)
                return _current;
        }
    }

    public void Record(LeanLessonAggregate lesson)
    {
        ArgumentNullException.ThrowIfNull(lesson);
        lock (_gate)
        {
            _pending.Add(lesson);
            Recompute();
        }
        _queue.Writer.TryWrite(lesson);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(database.Value.ConnectionString))
            return; // memory only (tests, offline dev)

        await Task.Yield();
        var nextRefresh = DateTimeOffset.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (migrations.Ready)
                {
                    await FlushAsync(stoppingToken);
                    if (clock.UtcNow >= nextRefresh)
                    {
                        await LoadAsync(stoppingToken);
                        nextRefresh = clock.UtcNow + RefreshInterval;
                    }
                }
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                wait.CancelAfter(TimeSpan.FromSeconds(30));
                try
                {
                    await _queue.Reader.WaitToReadAsync(wait.Token);
                }
                catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
                {
                    // periodic wake-up
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning("LEAN prior: database unavailable ({ErrorType}); using memory", ex.GetType().Name);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    private async Task FlushAsync(CancellationToken ct)
    {
        List<LeanLessonAggregate> batch = [];
        while (_queue.Reader.TryRead(out var lesson))
            batch.Add(lesson);
        if (batch.Count == 0)
            return;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HacekDbContext>();
            var day = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
            db.EngineLessonAggregates.AddRange(batch.Select(l => new EngineLessonAggregate
            {
                Day = day,
                Players = l.Players,
                Payload = JsonSerializer.Serialize(new Payload(l.Theta, l.WorldArm), Json),
            }));
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var lesson in batch)
                _queue.Writer.TryWrite(lesson); // retry later
            throw;
        }

        lock (_gate)
        {
            foreach (var lesson in batch)
            {
                _pending.Remove(lesson);
                _stored.Add(lesson);
            }
            Recompute();
        }
        logger.LogInformation("LEAN prior: stored {Count} lesson aggregate(s)", batch.Count);
    }

    private async Task LoadAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HacekDbContext>();
        var rows = await db.EngineLessonAggregates.AsNoTracking()
            .OrderByDescending(r => r.Id).Take(MaxLessons).ToListAsync(ct);
        var lessons = rows.Select(Parse).OfType<LeanLessonAggregate>().ToList();
        lock (_gate)
        {
            _stored = lessons;
            Recompute();
        }
        logger.LogInformation("LEAN prior: {Count} past lesson(s) loaded", lessons.Count);
    }

    private static LeanLessonAggregate? Parse(EngineLessonAggregate row)
    {
        try
        {
            var p = JsonSerializer.Deserialize<Payload>(row.Payload, Json);
            return p?.Theta is null || p.WorldArm is null
                ? null
                : new LeanLessonAggregate { Theta = p.Theta, WorldArm = p.WorldArm, Players = row.Players };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Caller holds the gate.</summary>
    private void Recompute()
    {
        var all = _stored.Concat(_pending).Take(MaxLessons).ToList();
        _current = LeanPriorMath.Combine(LeanPrior.Expert, all);
    }

    private sealed record Payload(double?[] Theta, double?[] WorldArm);
}
