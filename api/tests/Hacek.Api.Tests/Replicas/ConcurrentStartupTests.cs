using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Tests.Content;
using Hacek.Api.Tests.Infrastructure;
using Hacek.Database;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Hacek.Api.Tests.Replicas;

/// <summary>
/// Several replicas starting at once against one Postgres: migrations and content seeding run under the startup
/// advisory lock. Needs a Postgres admin connection string in HACEK_TEST_POSTGRES (e.g. the compose database);
/// without it the Postgres tests return early. Each run uses its own throwaway database.
/// </summary>
public sealed class ConcurrentStartupTests
{
    private const string Variable = "HACEK_TEST_POSTGRES";

    private static string? AdminConnection => Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } cs ? cs : null;

    [Fact]
    public async Task Concurrent_replicas_migrate_and_seed_exactly_once()
    {
        if (AdminConnection is not { } admin)
            return;
        var database = $"hacek_startup_{Guid.NewGuid():N}"[..30];
        await ExecuteAsync(admin, $"CREATE DATABASE \"{database}\"");
        var connection = new NpgsqlConnectionStringBuilder(admin) { Database = database, Pooling = false }.ConnectionString;
        try
        {
            // Three replicas migrate at the same moment (as DatabaseMigrationService does).
            await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(async () =>
            {
                await using (await StartupLock.AcquireAsync(connection, CancellationToken.None))
                {
                    await using var db = NewDb(connection);
                    await db.Database.MigrateAsync();
                }
            })));
            await using (var db = NewDb(connection))
                Assert.Empty(await db.Database.GetPendingMigrationsAsync());

            // ... then seed at the same moment: one inserts everything, the others find every key and insert nothing.
            var seed = ContentTestData.RepoSeed;
            var report = ContentValidation.Validate(seed);
            var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
            {
                await using var db = NewDb(connection);
                return await ContentSeeder.SeedAsync(db, seed, report, ContentTestData.Now, CancellationToken.None);
            })));

            var expectedScenarios = seed.Scenarios.Count(s => s.Approved && report.IsValid(ContentKind.Scenario, s.Id));
            Assert.Equal(expectedScenarios, results.Sum(r => r.Scenarios));
            Assert.Single(results, r => r.Total > 0);
            await using (var db = NewDb(connection))
            {
                Assert.Equal(expectedScenarios, await db.Scenarios.CountAsync());
                Assert.Equal(0, (await ContentSeeder.SeedAsync(db, seed, report, ContentTestData.Now, CancellationToken.None)).Total);
            }
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await ExecuteAsync(admin, $"DROP DATABASE IF EXISTS \"{database}\" WITH (FORCE)");
        }
    }

    [Fact]
    public async Task Startup_lock_is_exclusive_until_released()
    {
        if (AdminConnection is not { } admin)
            return;
        var first = await StartupLock.AcquireAsync(admin, CancellationToken.None);
        var second = Task.Run(() => StartupLock.AcquireAsync(admin, CancellationToken.None));
        await Task.Delay(300);
        Assert.False(second.IsCompleted);

        await first.DisposeAsync();
        await using var held = await second.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void No_data_protection_keys_are_needed()
    {
        // No cookies or antiforgery in the API: nothing registers Data Protection, so nothing would ever write a
        // key ring (read-only root filesystem in k8s, keys would differ per replica).
        using var factory = new OfflineApiFactory();
        Assert.Null(factory.Services.GetService<IDataProtectionProvider>());
    }

    private static HacekDbContext NewDb(string connection)
    {
        var builder = new DbContextOptionsBuilder<HacekDbContext>();
        HacekDbContext.Configure(builder, connection);
        return new HacekDbContext(builder.Options);
    }

    private static async Task ExecuteAsync(string connection, string sql)
    {
        await using var conn = new NpgsqlConnection(connection);
        await conn.OpenAsync();
        await using var command = new NpgsqlCommand(sql, conn);
        await command.ExecuteNonQueryAsync();
    }
}
