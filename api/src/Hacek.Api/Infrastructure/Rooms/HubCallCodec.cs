// Owner: rooms-hub (multi-replica).

using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>Hub calls as bus messages: the method name (only the contract's IPlayerHub/IHostHub methods), the
/// arguments as contract JSON in parameter order (serialized by declared type, so union discriminators survive),
/// and the result as contract JSON. Same options as the hub protocol (HacekJson).</summary>
public static class HubCallCodec
{
    /// <summary>Post: the caller's Join/HostJoin reply was written (args: none; the call id comes with the request).</summary>
    public const string Ack = "$ack";

    /// <summary>Post: the connection closed on its replica.</summary>
    public const string Disconnected = "$disconnected";

    public const string RoomInfoQuery = "roomInfo";
    public const string ReportQuery = "report";

    private static readonly FrozenDictionary<string, MethodInfo> Methods = typeof(IPlayerHub).GetMethods()
        .Concat(typeof(IHostHub).GetMethods())
        .ToFrozenDictionary(
            m => m.Name,
            m => typeof(GameHub).GetMethod(m.Name, [.. m.GetParameters().Select(p => p.ParameterType)])
                 ?? throw new InvalidOperationException($"GameHub does not implement {m.Name}."),
            StringComparer.Ordinal);

    private static JsonSerializerOptions Json => HacekJson.Options;

    /// <summary>The GameHub method for a contract method name, or null.</summary>
    public static MethodInfo? Find(string name) => name is not null && Methods.TryGetValue(name, out var m) ? m : null;

    public static RemoteRequest Hub(string method, string connectionId, params object?[] args) =>
        new(RemoteKind.Hub, method, connectionId, Encode(method, args));

    /// <summary>Fire-and-forget hub method (React).</summary>
    public static RemoteRequest Post(string method, string connectionId, params object?[] args) =>
        new(RemoteKind.Post, method, connectionId, Encode(method, args));

    /// <summary>The Join/HostJoin reply of call <paramref name="callId"/> was written to the connection.</summary>
    public static RemoteRequest AckOf(string connectionId, string callId) =>
        new(RemoteKind.Post, Ack, connectionId, [JsonSerializer.SerializeToElement(callId, Json)]);

    public static RemoteRequest DisconnectedOf(string connectionId) => new(RemoteKind.Post, Disconnected, connectionId, []);

    public static RemoteRequest Query(string query, string? arg) =>
        new(RemoteKind.Query, query, null, [JsonSerializer.SerializeToElement(arg, Json)]);

    /// <summary>Arguments for <paramref name="method"/>; throws JsonException on a shape mismatch.</summary>
    public static object?[] Bind(MethodInfo method, IReadOnlyList<JsonElement> args)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(args);
        var parameters = method.GetParameters();
        if (parameters.Length != args.Count)
            throw new JsonException("Argument count mismatch.");
        var bound = new object?[parameters.Length];
        for (var i = 0; i < parameters.Length; i++)
            bound[i] = args[i].Deserialize(parameters[i].ParameterType, Json);
        return bound;
    }

    /// <summary>The awaited result of a hub method's task (null for a plain Task).</summary>
    public static object? ResultObject(MethodInfo method, Task completed)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(completed);
        return method.ReturnType.IsGenericType
            ? completed.GetType().GetProperty(nameof(Task<object>.Result))!.GetValue(completed)
            : null;
    }

    /// <summary>The result as contract JSON (by the method's declared result type); null for a plain Task.</summary>
    public static JsonElement? Encode(MethodInfo method, object? result)
    {
        ArgumentNullException.ThrowIfNull(method);
        return method.ReturnType.IsGenericType
            ? JsonSerializer.SerializeToElement(result, method.ReturnType.GetGenericArguments()[0], Json)
            : null;
    }

    public static T? Read<T>(JsonElement? json) => json is { } element ? element.Deserialize<T>(Json) : default;

    public static string? ReadString(IReadOnlyList<JsonElement> args, int index) =>
        args.Count > index && args[index].ValueKind == JsonValueKind.String ? args[index].GetString() : null;

    private static JsonElement[] Encode(string method, object?[] args)
    {
        var target = Find(method) ?? throw new ArgumentException($"Unknown hub method {method}.", nameof(method));
        var parameters = target.GetParameters();
        if (parameters.Length != args.Length)
            throw new ArgumentException($"{method} takes {parameters.Length} arguments.", nameof(args));
        var encoded = new JsonElement[args.Length];
        for (var i = 0; i < args.Length; i++)
            encoded[i] = JsonSerializer.SerializeToElement(args[i], parameters[i].ParameterType, Json);
        return encoded;
    }
}

/// <summary>A REST read answered by the owning replica. <see cref="Forwarded"/> false: handle it locally.</summary>
public readonly record struct RemoteQuery<T>(bool Forwarded, T? Value, HubErrorCode? Error);

public static class RemoteQueries
{
    /// <summary>Runs a room query (<see cref="HubCallCodec.RoomInfoQuery"/>, <see cref="HubCallCodec.ReportQuery"/>)
    /// on the replica that owns the room. Not forwarded when the room is local, free or there is one replica.</summary>
    public static async Task<RemoteQuery<T>> QueryAsync<T>(this ICommandBus bus, string code, string query, string? arg,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(bus);
        if (!bus.IsActive)
            return default;
        var reply = await bus.SendAsync(code, HubCallCodec.Query(query, arg), ct).ConfigureAwait(false);
        return reply.Status switch
        {
            RemoteStatus.NotOwned => default,
            RemoteStatus.Ok => new RemoteQuery<T>(true, HubCallCodec.Read<T>(reply.Result), null),
            RemoteStatus.Error => new RemoteQuery<T>(true, default, ParseCode(reply.Error)),
            _ => new RemoteQuery<T>(true, default, HubErrorCode.Invalid),
        };
    }

    /// <summary>REST reads: the owner's answer when another replica runs the room, else the local room (restored from
    /// its snapshot if needed). A restore that loses the lease race re-reads the owner and forwards there (at most
    /// <paramref name="retries"/> times), so a room that just moved is never reported as missing.</summary>
    public static async Task<(RemoteQuery<T> Remote, Room? Room)> QueryOrRestoreAsync<T>(this ICommandBus bus,
        RoomRegistry registry, string code, string query, string? arg, CancellationToken ct, int retries = 3)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(registry);
        for (var attempt = 0; ; attempt++)
        {
            var remote = await bus.QueryAsync<T>(code, query, arg, ct).ConfigureAwait(false);
            if (remote.Forwarded)
                return (remote, null);
            var lookup = await registry.LookupAsync(code, ct).ConfigureAwait(false);
            if (lookup.Room is not null || !lookup.OwnedElsewhere || attempt >= retries || !bus.IsActive)
                return (default, lookup.Room);
            await Task.Delay(RedisCommandBus.RetryDelay, ct).ConfigureAwait(false);
        }
    }

    private static HubErrorCode ParseCode(string? wire) =>
        Enum.GetValues<HubErrorCode>().FirstOrDefault(c => c.WireName() == wire, HubErrorCode.Invalid);
}
