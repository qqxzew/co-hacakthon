// Owner: rooms-hub.

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>Redis key names (api/CLAUDE.md "Ownership across replicas"). All deleted when the room closes.</summary>
public static class RoomKeys
{
    public static string State(string code) => $"room:{code}:state";

    public static string Owner(string code) => $"room:{code}:owner";

    public static string Commands(string code) => $"room:{code}:cmd";
}
