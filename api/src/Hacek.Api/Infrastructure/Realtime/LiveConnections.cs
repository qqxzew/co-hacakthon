using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

namespace Hacek.Api.Infrastructure.Realtime;

/// <summary>The hub connections open on this replica (connectionId → caller context), so shutdown and a lost room
/// lease can close them: the client reconnects (to another replica) and joins again with its sessionId.
/// Process memory only; connection ids are never logged.</summary>
public sealed class LiveConnections
{
    private readonly ConcurrentDictionary<string, HubCallerContext> _items = new(StringComparer.Ordinal);

    public int Count => _items.Count;

    public void Add(HubCallerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _items[context.ConnectionId] = context;
    }

    public void Remove(string connectionId)
    {
        if (connectionId is not null)
            _items.TryRemove(connectionId, out _);
    }

    /// <summary>Closes one connection if it is open here.</summary>
    public bool Abort(string connectionId)
    {
        if (connectionId is null || !_items.TryRemove(connectionId, out var context))
            return false;
        context.Abort();
        return true;
    }

    /// <summary>Closes every connection; returns how many.</summary>
    public int AbortAll()
    {
        var closed = 0;
        foreach (var connectionId in _items.Keys)
        {
            if (Abort(connectionId))
                closed++;
        }
        return closed;
    }
}
