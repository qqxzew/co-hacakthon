using Hacek.Api.Infrastructure.Time;

namespace Hacek.Api.Features.Game.Domain;

/// <summary>Production timers: a one-shot System.Threading.Timer per scheduled deadline, measured against
/// <see cref="IClock"/>. The Room keeps the handle (a Timer must stay referenced to fire).</summary>
public sealed class SystemTimerFactory(IClock clock) : ITimerFactory
{
    /// <summary>Fire slightly late rather than early, so the Tick always finds the deadline due.</summary>
    private static readonly TimeSpan Slack = TimeSpan.FromMilliseconds(2);

    /// <summary>Longer delays are clamped; the room then re-arms (Tick with nothing due is harmless).</summary>
    private static readonly TimeSpan MaxDelay = TimeSpan.FromHours(6);

    public IDisposable Schedule(DateTimeOffset dueAt, Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var delay = dueAt - clock.UtcNow + Slack;
        if (delay < TimeSpan.Zero)
            delay = TimeSpan.Zero;
        if (delay > MaxDelay)
            delay = MaxDelay;
        return new Timer(static s => ((Action)s!)(), callback, delay, Timeout.InfiniteTimeSpan);
    }
}
