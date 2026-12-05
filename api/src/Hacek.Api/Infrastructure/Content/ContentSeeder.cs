// Owner: content.

using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Time;
using Hacek.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Content;

/// <summary>At startup (after migrations, MigrationState.Ready), inserts content/*.json items whose id/slug is
/// missing from Postgres. Never updates existing rows (the admin may have edited them). Retries with backoff
/// while the DB is down; never crashes the host.
/// Only approved items that pass <see cref="ContentValidation"/> are inserted (brands have no approval:
/// every valid brand is inserted).</summary>
public sealed class ContentSeeder(
    IServiceScopeFactory scopes,
    JsonContentCatalog json,
    MigrationState migrations,
    IOptions<ContentOptions> options,
    IContentCatalog catalog,
    IClock clock,
    ILogger<ContentSeeder> logger) : BackgroundService
{
    internal static readonly TimeSpan ReadyPoll = TimeSpan.FromSeconds(1);
    internal static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    /// <summary>Rows inserted by one seeding pass, per table.</summary>
    public sealed record SeedResult(int Brands, int Scenarios, int Articles, int Stats)
    {
        public int Total => Brands + Scenarios + Articles + Stats;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Seed)
            return;

        await Task.Yield(); // never delay host startup
        try
        {
            while (!migrations.Ready)
                await Task.Delay(ReadyPoll, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        ContentSeed seed;
        ContentReport report;
        try
        {
            seed = json.Seed;
            report = json.Report;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            // A broken seed is a deployment error; retrying can't fix it. The JSON catalog reports it too.
            logger.LogError("Content seed not loaded ({ErrorType}); nothing seeded", ex.GetType().Name);
            return;
        }

        for (var attempt = 1; !stoppingToken.IsCancellationRequested; attempt++)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<HacekDbContext>();
                var result = await SeedAsync(db, seed, report, clock.UtcNow, stoppingToken);
                logger.LogInformation(
                    "Content seeded: {Brands} brands, {Scenarios} scenarios, {Articles} articles, {Stats} stats inserted",
                    result.Brands, result.Scenarios, result.Articles, result.Stats);
                if (result.Total > 0)
                    catalog.Invalidate();
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // A concurrent replica inserting the same keys lands here too; the next pass skips them.
                var delay = Backoff(attempt);
                logger.LogWarning("Content seeding failed (attempt {Attempt}, {ErrorType}); retrying in {DelaySeconds} s",
                    attempt, ex.GetType().Name, (int)delay.TotalSeconds);
                try
                {
                    await Task.Delay(delay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    /// <summary>2 s, 4 s, 8 s, ... capped at 30 s.</summary>
    internal static TimeSpan Backoff(int attempt) =>
        TimeSpan.FromSeconds(Math.Min(MaxDelay.TotalSeconds, FirstDelay.TotalSeconds * Math.Pow(2, Math.Min(attempt - 1, 10))));

    /// <summary>One pass: inserts the missing approved, valid seed items in a single SaveChanges.
    /// Existing rows (same id/slug) are never touched. On Postgres the pass is one transaction under the startup
    /// advisory lock (<see cref="StartupLock"/>): replicas starting together seed one after another, and the later
    /// ones find every key present and insert nothing (no unique-key conflicts).</summary>
    public static async Task<SeedResult> SeedAsync(HacekDbContext db, ContentSeed seed, ContentReport report,
        DateTimeOffset now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(report);

        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        await StartupLock.LockTransactionAsync(db, ct);

        var brandIds = (await db.Brands.AsNoTracking().Select(x => x.Id).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var scenarioIds = (await db.Scenarios.AsNoTracking().Select(x => x.Id).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var slugs = (await db.Articles.AsNoTracking().Select(x => x.Slug).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var statIds = (await db.Stats.AsNoTracking().Select(x => x.Id).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);

        var brands = 0;
        foreach (var brand in seed.Brands)
            if (report.IsValid(ContentKind.Brand, brand.Id) && brandIds.Add(brand.Id))
            {
                db.Brands.Add(ContentMapping.NewRow(brand));
                brands++;
            }

        var scenarios = 0;
        foreach (var scenario in seed.Scenarios)
            if (scenario.Approved && report.IsValid(ContentKind.Scenario, scenario.Id) && scenarioIds.Add(scenario.Id))
            {
                db.Scenarios.Add(ContentMapping.NewRow(scenario, now));
                scenarios++;
            }

        var articles = 0;
        foreach (var article in seed.Articles.Select(a => a.File))
            if (article.Approved && report.IsValid(ContentKind.Article, article.Slug) && slugs.Add(article.Slug))
            {
                db.Articles.Add(ContentMapping.NewRow(article, now));
                articles++;
            }

        var stats = 0;
        foreach (var stat in seed.Stats)
            if (stat.Approved && report.IsValid(ContentKind.Stat, stat.Id) && statIds.Add(stat.Id))
            {
                db.Stats.Add(ContentMapping.NewRow(stat, now));
                stats++;
            }

        if (brands + scenarios + articles + stats > 0)
            await db.SaveChangesAsync(ct);
        if (transaction is not null)
            await transaction.CommitAsync(ct);
        return new SeedResult(brands, scenarios, articles, stats);
    }
}
