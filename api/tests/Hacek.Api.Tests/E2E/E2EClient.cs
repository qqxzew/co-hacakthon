using System.Text.Json;
using System.Text.Json.Nodes;
using Hacek.Api.Features.Game;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Tests.Contract;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace Hacek.Api.Tests.E2E;

/// <summary>One received event: name, raw JSON (null for argument-less events), the payload deserialized strictly
/// with HacekJson into its contract record, and the virtual time it arrived at.</summary>
public sealed record Received(int Seq, string Name, string? Raw, object? Payload, DateTimeOffset At);

/// <summary>
/// A SignalR client that records every event of its role's contract event set (IHostClient / IPlayerClient) as raw
/// JSON and checks each payload against the contract on arrival: strict HacekJson deserialization (unknown or
/// missing keys, wrong types, bad enums fail) and an exact round-trip back to the same JSON.
/// </summary>
public sealed class E2EClient : IAsyncDisposable
{
    private readonly Lock _gate = new();
    private readonly List<Received> _events = [];
    private readonly HashSet<string> _flushes = new(StringComparer.Ordinal);
    private readonly List<string> _contractErrors = [];
    private readonly Func<DateTimeOffset> _now;

    public E2EClient(HubConnection connection, bool host, string label, Func<DateTimeOffset> now)
    {
        Connection = connection;
        IsHost = host;
        Label = label;
        _now = now;

        var events = host ? typeof(IHostClient) : typeof(IPlayerClient);
        foreach (var method in events.GetMethods())
        {
            var name = method.Name;
            var parameters = method.GetParameters();
            if (parameters.Length == 0)
            {
                connection.On(name, Type.EmptyTypes, _ =>
                {
                    Record(name, null, null);
                    return Task.CompletedTask;
                });
            }
            else
            {
                var type = parameters[0].ParameterType;
                connection.On(name, [typeof(JsonElement)], args =>
                {
                    var raw = ((JsonElement)args[0]!).GetRawText();
                    Record(name, raw, Check(name, raw, type));
                    return Task.CompletedTask;
                });
            }
        }

        connection.On(E2EApp.FlushEvent, [typeof(string)], args =>
        {
            lock (_gate)
                _flushes.Add((string)args[0]!);
            return Task.CompletedTask;
        });
    }

    public HubConnection Connection { get; }
    public bool IsHost { get; }
    public string Label { get; }

    public IReadOnlyList<Received> Events
    {
        get
        {
            lock (_gate)
                return [.. _events];
        }
    }

    public IReadOnlyList<string> ContractErrors
    {
        get
        {
            lock (_gate)
                return [.. _contractErrors];
        }
    }

    public int Count
    {
        get
        {
            lock (_gate)
                return _events.Count;
        }
    }

    public IReadOnlyList<Received> Since(int index)
    {
        lock (_gate)
            return index >= _events.Count ? [] : _events.GetRange(index, _events.Count - index);
    }

    public IEnumerable<T> All<T>(string name) => Events.Where(e => e.Name == name).Select(e => (T)e.Payload!);

    public async Task WaitFlushAsync(string token, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (true)
        {
            lock (_gate)
            {
                if (_flushes.Remove(token))
                    return;
            }
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"{Label}: flush marker {token} never arrived.");
            await Task.Delay(1);
        }
    }

    /// <summary>Polls until an event with this name arrived after <paramref name="fromIndex"/>.</summary>
    public async Task<Received> WaitForAsync(string name, int fromIndex = 0, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (true)
        {
            var hit = Since(fromIndex).FirstOrDefault(e => e.Name == name);
            if (hit is not null)
                return hit;
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"{Label}: no {name} event.");
            await Task.Delay(2);
        }
    }

    /// <summary>Invokes a hub method; arguments are passed through as given (use <see cref="Json{T}"/> for unions so
    /// the discriminator is written).</summary>
    public Task<T> Call<T>(string method, params object?[] args) => Connection.InvokeCoreAsync<T>(method, args);

    public Task Call(string method, params object?[] args) => Connection.InvokeCoreAsync(method, args);

    /// <summary>The hub error code of a rejected call (HubException message), or null when it resolved.</summary>
    public async Task<string?> RejectionAsync(string method, params object?[] args)
    {
        try
        {
            await Connection.InvokeCoreAsync<JsonElement?>(method, args);
            return null;
        }
        catch (HubException ex)
        {
            return ex.Message;
        }
    }

    /// <summary>Serializes a union value through its declared base type (writes "kind"/"item").</summary>
    public static JsonElement Json<T>(T value) => JsonSerializer.SerializeToElement(value, HacekJson.Options);

    private void Record(string name, string? raw, object? payload)
    {
        lock (_gate)
            _events.Add(new Received(_events.Count, name, raw, payload, _now()));
    }

    private object? Check(string name, string raw, Type type)
    {
        try
        {
            var typed = JsonSerializer.Deserialize(raw, type, HacekJson.Options)
                        ?? throw new JsonException("null payload");
            var back = JsonSerializer.SerializeToNode(typed, type, HacekJson.Options);
            var diffs = JsonDiff.Compare(JsonNode.Parse(raw), back);
            if (diffs.Count > 0)
                AddError($"{name}: round-trip differs: {string.Join("; ", diffs)}");
            return typed;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            AddError($"{name}: not a contract {type.Name}: {ex.Message} :: {raw}");
            return null;
        }
    }

    private void AddError(string error)
    {
        lock (_gate)
            _contractErrors.Add($"[{Label}] {error}");
    }

    public async ValueTask DisposeAsync() => await Connection.DisposeAsync();
}
