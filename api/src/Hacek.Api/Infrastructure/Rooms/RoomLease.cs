// Owner: rooms-hub. Multi-replica ownership is build step 11; until then this is the single-replica no-op.

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>Redis lease room:{code}:owner = replica id (renew 5 s, TTL 15 s) in step 11.</summary>
public interface IRoomLease
{
    /// <summary>True when this replica owns (or just took) the room.</summary>
    Task<bool> TryAcquireAsync(string code, CancellationToken ct);

    Task ReleaseAsync(string code, CancellationToken ct);
}

public sealed class SingleReplicaLease : IRoomLease
{
    public Task<bool> TryAcquireAsync(string code, CancellationToken ct) => Task.FromResult(true);

    public Task ReleaseAsync(string code, CancellationToken ct) => Task.CompletedTask;
}
