// Owner: rooms-hub.

using System.Runtime.CompilerServices;

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>
/// Runs an action right after a hub invocation's completion (its result) has been written to the connection
/// (realtime.ts: the resync follows a successful Join/HostJoin). <see cref="HubErrorProtocol.WriteMessage"/> reports
/// each written completion; the action runs there, under the connection's write lock, so every event the action
/// causes is written after the ack. If the completion is never written (another protocol, a dead connection) the
/// action runs after <see cref="Fallback"/>. Keyed by the result instance (weakly), so nothing leaks.
/// </summary>
public static class AfterAck
{
    public static readonly TimeSpan Fallback = TimeSpan.FromSeconds(2);

    private static readonly ConditionalWeakTable<object, Hook> Hooks = new();

    /// <param name="result">The exact object the hub method returns.</param>
    public static void Run(object result, Action action)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(action);
        var hook = new Hook(action);
        Hooks.AddOrUpdate(result, hook);
        _ = FallbackAsync(hook);
    }

    /// <summary>Called by the hub protocol after a completion with a result was serialized to a connection.</summary>
    internal static void Written(object? result)
    {
        if (result is null || !Hooks.TryGetValue(result, out var hook))
            return;
        Hooks.Remove(result);
        hook.Fire();
    }

    private static async Task FallbackAsync(Hook hook)
    {
        await Task.Delay(Fallback).ConfigureAwait(false);
        hook.Fire();
    }

    private sealed class Hook(Action action)
    {
        private int _fired;

        public void Fire()
        {
            if (Interlocked.Exchange(ref _fired, 1) == 0)
                action();
        }
    }
}
