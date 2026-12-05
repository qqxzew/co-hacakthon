using System.Text.Json;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Features.Game.Domain;

/// <summary>Snapshot (de)serialization: the contract's strict HacekJson rules (camelCase, enums as strings,
/// Iso times, unknown keys rejected), so contract records inside the state round-trip exactly.</summary>
public static class RoomStateJson
{
    public static byte[] Serialize(RoomState state) => JsonSerializer.SerializeToUtf8Bytes(state, HacekJson.Options);

    /// <exception cref="JsonException">Corrupt or incompatible snapshot (the registry then treats the room as gone).</exception>
    public static RoomState Deserialize(ReadOnlySpan<byte> json) =>
        JsonSerializer.Deserialize<RoomState>(json, HacekJson.Options)
        ?? throw new JsonException("Empty room snapshot.");
}
