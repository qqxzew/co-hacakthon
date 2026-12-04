using Hacek.Database;
using Microsoft.EntityFrameworkCore;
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
/// and readiness reports the database/migrations until the schema exists. EF Core takes a migration lock,
/// so concurrent replicas are safe.</summary>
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
                await using var db = CreateMigrationContext();
                await db.Database.MigrateAsync(stoppingToken);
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
