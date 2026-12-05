using Hacek.Api.Infrastructure.Config;
using Microsoft.Extensions.Options;
using Npgsql;
using StackExchange.Redis;

namespace Hacek.Api.Infrastructure.Health;

/// <summary>A dependency that must be reachable for the replica to take traffic.</summary>
public interface IReadinessCheck
{
    string Name { get; }
    Task<bool> IsReachableAsync(CancellationToken ct);
}

public static class ReadinessSetup
{
    public static IServiceCollection AddHacekReadiness(this IServiceCollection services)
    {
        services.AddSingleton<IReadinessCheck, PostgresReadinessCheck>();
        services.AddSingleton<IReadinessCheck, RedisReadinessCheck>();
        services.AddSingleton<IReadinessCheck, MigrationsReadinessCheck>();
        services.AddSingleton<ReadinessProbe>();
        return services;
    }
}

/// <summary>Runs all checks in parallel under one short timeout; a throwing or slow check counts as unreachable.</summary>
public sealed class ReadinessProbe(IEnumerable<IReadinessCheck> checks)
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    /// <returns>Names of the unreachable dependencies (empty = ready).</returns>
    public async Task<IReadOnlyList<string>> UnreachableAsync(CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(Timeout);
        var results = await Task.WhenAll(checks.Select(async check => (check.Name, Ok: await SafeAsync(check, cts.Token))));
        return [.. results.Where(r => !r.Ok).Select(r => r.Name)];
    }

    private static async Task<bool> SafeAsync(IReadinessCheck check, CancellationToken ct)
    {
        try
        {
            return await check.IsReachableAsync(ct).WaitAsync(ct);
        }
        catch (Exception)
        {
            return false;
        }
    }
}

internal sealed class PostgresReadinessCheck(IOptions<DatabaseOptions> options) : IReadinessCheck
{
    public string Name => "postgres";

    // Plain Npgsql instead of DbContext.CanConnect: no EF error log on every failed probe.
    public async Task<bool> IsReachableAsync(CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(options.Value.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT 1", connection);
        await command.ExecuteScalarAsync(ct);
        return true;
    }
}

/// <summary>Postgres answering <c>SELECT 1</c> isn't enough: with Database:Migrate the schema may not exist yet.</summary>
internal sealed class MigrationsReadinessCheck(MigrationState state) : IReadinessCheck
{
    public string Name => "migrations";

    public Task<bool> IsReachableAsync(CancellationToken ct) => Task.FromResult(state.Ready);
}

internal sealed class RedisReadinessCheck(IServiceProvider services) : IReadinessCheck
{
    public string Name => "redis";

    public async Task<bool> IsReachableAsync(CancellationToken ct)
    {
        // The first resolve creates the multiplexer, which may block up to its connect timeout.
        var redis = await Task.Run(services.GetRequiredService<IConnectionMultiplexer>, ct).WaitAsync(ct);
        if (!redis.IsConnected)
            return false;
        await redis.GetDatabase().PingAsync().WaitAsync(ct);
        return true;
    }
}
