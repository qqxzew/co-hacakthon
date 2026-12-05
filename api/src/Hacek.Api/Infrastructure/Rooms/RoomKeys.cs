// Owner: rooms-hub.

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>Redis key and channel names (api/CLAUDE.md "Ownership across replicas", ARCHITECTURE.md "Multi-replica").
/// State and owner are deleted/released when the room closes; the ended marker (no data, the code only) lives until
/// the room's ExpiresAt so every replica answers 'roomEnded'.</summary>
public static class RoomKeys
{
    public static string State(string code) => $"room:{code}:state";

    public static string Owner(string code) => $"room:{code}:owner";

    public static string Commands(string code) => $"room:{code}:cmd";

    public static string Ended(string code) => $"room:{code}:ended";

    /// <summary>Pub/sub channel of one replica: forwarded commands and their replies.</summary>
    public static string ReplicaChannel(string replicaId) => $"hacek:replica:{replicaId}";

    /// <summary>Pub/sub channel: a replica that shut down announces the rooms it released.</summary>
    public const string HandoffChannel = "hacek:handoff";
}
