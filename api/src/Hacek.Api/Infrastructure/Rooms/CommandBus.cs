// Owner: rooms-hub. Step 11 forwards commands to the owner replica over room:{code}:cmd; until then no-op.

namespace Hacek.Api.Infrastructure.Rooms;

public interface ICommandBus
{
    /// <summary>Step 11: forward a hub call to the owning replica. Single replica: never called (the registry
    /// always owns the room), returns false.</summary>
    Task<bool> TryForwardAsync(string code, string method, ReadOnlyMemory<byte> payload, CancellationToken ct);
}

public sealed class LocalCommandBus : ICommandBus
{
    public Task<bool> TryForwardAsync(string code, string method, ReadOnlyMemory<byte> payload, CancellationToken ct) =>
        Task.FromResult(false);
}
