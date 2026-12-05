using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Tests.Infrastructure;
using Hacek.Database;
using Microsoft.Extensions.DependencyInjection;
using static Hacek.Api.Tests.Content.ContentTestData;

namespace Hacek.Api.Tests.Content;

public sealed class FallbackContentCatalogTests
{
    private static readonly ContentOptions Options = new() { CacheSeconds = 60, DbTimeoutMs = 200 };
    private static readonly ContentSnapshot DbSnapshot = Snapshot(scenarios: [Scenario("db-1")], source: "db");

    private static JsonContentCatalog Json() => new(RepoContentDirectory);

    [Fact]
    public async Task Uses_the_database_when_it_has_approved_scenarios()
    {
        var db = new FakeCatalog(DbSnapshot);
        var catalog = FallbackContentCatalog.Over(db, Json(), Options, new FakeClock());
        Assert.Same(DbSnapshot, await catalog.GetAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Falls_back_to_json_when_the_database_throws()
    {
        var db = new FakeCatalog(_ => throw new InvalidOperationException("db down"));
        var snapshot = await FallbackContentCatalog.Over(db, Json(), Options, new FakeClock()).GetAsync(CancellationToken.None);
        Assert.Equal("json", snapshot.Source);
        Assert.NotEmpty(snapshot.Scenarios);
    }

    [Fact]
    public async Task Falls_back_to_json_when_the_database_has_no_approved_scenarios()
    {
        var db = new FakeCatalog(Snapshot(source: "db"));
        var snapshot = await FallbackContentCatalog.Over(db, Json(), Options, new FakeClock()).GetAsync(CancellationToken.None);
        Assert.Equal("json", snapshot.Source);
    }

    [Fact]
    public async Task Falls_back_to_json_when_the_database_times_out()
    {
        var db = new FakeCatalog(async ct =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return DbSnapshot;
        });
        var snapshot = await FallbackContentCatalog.Over(db, Json(), Options, new FakeClock()).GetAsync(CancellationToken.None);
        Assert.Equal("json", snapshot.Source);
    }

    [Fact]
    public async Task Caller_cancellation_propagates()
    {
        var db = new FakeCatalog(async ct =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return DbSnapshot;
        });
        var catalog = FallbackContentCatalog.Over(db, Json(), new ContentOptions { DbTimeoutMs = 60_000 }, new FakeClock());
        using var cts = new CancellationTokenSource(50);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await catalog.GetAsync(cts.Token));
    }

    [Fact]
    public async Task Caches_for_cache_seconds_and_reloads_after_invalidate()
    {
        var clock = new FakeClock();
        var db = new FakeCatalog(DbSnapshot);
        var catalog = FallbackContentCatalog.Over(db, Json(), Options, clock);

        await catalog.GetAsync(CancellationToken.None);
        await catalog.GetAsync(CancellationToken.None);
        Assert.Equal(1, db.Calls);

        clock.Advance(TimeSpan.FromSeconds(61));
        await catalog.GetAsync(CancellationToken.None);
        Assert.Equal(2, db.Calls);

        catalog.Invalidate();
        await catalog.GetAsync(CancellationToken.None);
        Assert.Equal(3, db.Calls);
        Assert.Equal(1, db.Invalidations);
    }

    [Fact]
    public async Task The_json_fallback_is_cached_too()
    {
        var db = new FakeCatalog(_ => throw new InvalidOperationException("db down"));
        var catalog = FallbackContentCatalog.Over(db, Json(), Options, new FakeClock());
        await catalog.GetAsync(CancellationToken.None);
        await catalog.GetAsync(CancellationToken.None);
        Assert.Equal(1, db.Calls);
    }

    [Fact]
    public async Task Unreachable_postgres_falls_back_to_json()
    {
        var services = new ServiceCollection();
        services.AddDbContext<HacekDbContext>(o => HacekDbContext.Configure(o,
            "Host=127.0.0.1;Port=1;Database=hacek;Username=hacek;Password=test;Timeout=1"));
        await using var provider = services.BuildServiceProvider();

        var json = Json();
        var db = new DbContentCatalog(provider.GetRequiredService<IServiceScopeFactory>(), json);
        var catalog = new FallbackContentCatalog(db, json,
            Microsoft.Extensions.Options.Options.Create(new ContentOptions { DbTimeoutMs = 5000 }), new FakeClock());

        var snapshot = await catalog.GetAsync(CancellationToken.None);
        Assert.Equal("json", snapshot.Source);
        Assert.NotEmpty(snapshot.Scenarios);
        await Assert.ThrowsAnyAsync<Exception>(async () => await db.GetAsync(CancellationToken.None));
    }
}
