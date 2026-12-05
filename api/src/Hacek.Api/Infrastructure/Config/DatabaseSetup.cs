using Hacek.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Config;

public static class DatabaseSetup
{
    public static IServiceCollection AddHacekDatabase(this IServiceCollection services)
    {
        services.AddDbContext<HacekDbContext>((sp, builder) =>
            HacekDbContext.Configure(builder, sp.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString));
        services.AddSingleton<MigrationState>();
        services.AddHostedService<DatabaseMigrationService>();
        return services;
    }
}

/// <summary>Whether the schema is usable. Readiness reports "migrations" until it is.</summary>
public sealed class MigrationState(IOptions<DatabaseOptions> options)
{
    private volatile bool _applied;

    /// <summary>True once migrations are applied, or always when Database:Migrate is off (the schema
    /// is then managed outside the app).</summary>
    public bool Ready => !options.Value.Migrate || _applied;

    public void MarkApplied() => _applied = true;
}

/// <summary>Applies EF migrations in the background when Database:Migrate is true, retrying with backoff
/// until they succeed or the host stops. An unreachable database never crashes the app: liveness stays up
/// and readiness reports the database/migrations until the schema exists. Several replicas starting at once:
/// the migration runs under <see cref="StartupLock"/> (one Postgres advisory lock shared with the content seeder),
/// on top of EF Core's own migration lock, so exactly one replica migrates and the others find nothing to do.</summary>
internal sealed class DatabaseMigrationService(
    IOptions<DatabaseOptions> options,
    MigrationState state,
    ILoggerFactory loggerFactory,
    ILogger<DatabaseMigrationService> logger) : BackgroundService
{
    internal static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Migrate)
            return;

        await Task.Yield(); // never delay host startup
        for (var attempt = 1; !stoppingToken.IsCancellationRequested; attempt++)
        {
            try
            {
                await using (await StartupLock.AcquireAsync(options.Value.ConnectionString, stoppingToken))
                {
                    await using var db = CreateMigrationContext();
                    await db.Database.MigrateAsync(stoppingToken);
                }
                state.MarkApplied();
                logger.LogInformation("Database migrations applied");
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                var delay = Backoff(attempt);
                logger.LogWarning("Database migrations not applied (attempt {Attempt}, {ErrorType}: {Error}); retrying in {DelaySeconds} s",
                    attempt, ex.GetType().Name, ex.Message, (int)delay.TotalSeconds);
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

    /// <summary>A context only for migrating. EF logs the expected failures of a first start (no history
    /// table yet, database not up yet) as errors; here they are Debug, and the outcome is logged above.</summary>
    private HacekDbContext CreateMigrationContext()
    {
        var builder = new DbContextOptionsBuilder<HacekDbContext>();
        HacekDbContext.Configure(builder, options.Value.ConnectionString)
            .UseLoggerFactory(loggerFactory)
            .ConfigureWarnings(w => w.Log(
                (RelationalEventId.CommandError, LogLevel.Debug),
                (RelationalEventId.ConnectionError, LogLevel.Debug)));
        return new HacekDbContext(builder.Options);
    }
}

/// <summary>
/// The cluster-wide startup lock (Postgres advisory lock <see cref="Key"/>): migrations (session lock on a dedicated
/// connection) and content seeding (transaction lock, <see cref="LockTransactionAsync"/>) never run concurrently on
/// two replicas. Released when the connection/transaction ends, also if the replica dies.
/// </summary>
public static class StartupLock
{
    /// <summary>"Hacek" + 1: unique to this app within the database.</summary>
    public const long Key = 0x4861_6365_6B00_0001;

    /// <summary>Blocks until the lock is ours; dispose to release it (explicit unlock: a pooled connection keeps
    /// its session, and with it the lock, after Close).</summary>
    public static async Task<IAsyncDisposable> AcquireAsync(string connectionString, CancellationToken ct)
    {
        var connection = new NpgsqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(ct);
            await using (var command = new NpgsqlCommand("SELECT pg_advisory_lock(@key)", connection))
            {
                command.Parameters.AddWithValue("key", Key);
                await command.ExecuteNonQueryAsync(ct);
            }
            return new Held(connection);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private sealed class Held(NpgsqlConnection connection) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", connection);
                command.Parameters.AddWithValue("key", Key);
                await command.ExecuteNonQueryAsync();
            }
            catch (Exception) when (connection.FullState != System.Data.ConnectionState.Open)
            {
                // The session is gone, and the lock with it.
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }

    /// <summary>Takes the lock for the current transaction of <paramref name="db"/> (Postgres only; other providers,
    /// e.g. the in-memory test provider, have no concurrency to guard against and skip it).</summary>
    public static async Task LockTransactionAsync(HacekDbContext db, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Key})", ct);
    }
}
