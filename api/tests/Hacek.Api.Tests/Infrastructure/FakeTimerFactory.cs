using Hacek.Api.Features.Game.Domain;

namespace Hacek.Api.Tests.Infrastructure;

/// <summary>
/// Deterministic timers over <see cref="FakeClock"/>. Nothing fires on its own: <see cref="AdvanceAsync"/> moves
/// the clock forward deadline by deadline, fires each due callback in due order and awaits
/// <c>drain</c> (usually <c>room.DrainAsync</c>) after each, so timers the room re-arms inside the window fire too.
/// </summary>
public sealed class FakeTimerFactory(FakeClock clock) : ITimerFactory
{
    private readonly Lock _gate = new();
    private readonly List<Entry> _entries = [];
    private long _sequence;

    public IDisposable Schedule(DateTimeOffset dueAt, Action callback)
    {
        lock (_gate)
        {
            var entry = new Entry(this, dueAt, ++_sequence, callback);
            _entries.Add(entry);
            return entry;
        }
    }

    /// <summary>Armed, not yet fired timers.</summary>
    public int Pending
    {
        get
        {
            lock (_gate)
                return _entries.Count;
        }
    }

    /// <summary>Earliest armed deadline, or null.</summary>
    public DateTimeOffset? NextDue
    {
        get
        {
            lock (_gate)
                return _entries.Count == 0 ? null : _entries.Min(e => e.DueAt);
        }
    }

    public Task AdvanceAsync(TimeSpan by, Func<Task> drain) => AdvanceToAsync(clock.UtcNow + by, drain);

    public async Task AdvanceToAsync(DateTimeOffset target, Func<Task> drain)
    {
        ArgumentNullException.ThrowIfNull(drain);
        while (true)
        {
            Entry? next;
            lock (_gate)
            {
                next = _entries.Where(e => e.DueAt <= target).OrderBy(e => e.DueAt).ThenBy(e => e.Sequence).FirstOrDefault();
                if (next is not null)
                    _entries.Remove(next);
            }

            if (next is null)
                break;
            if (next.DueAt > clock.UtcNow)
                clock.Set(next.DueAt);
            next.Callback();
            await drain();
        }

        if (target > clock.UtcNow)
            clock.Set(target);
        await drain();
    }

    private void Cancel(Entry entry)
    {
        lock (_gate)
            _entries.Remove(entry);
    }

    private sealed class Entry(FakeTimerFactory owner, DateTimeOffset dueAt, long sequence, Action callback) : IDisposable
    {
        public DateTimeOffset DueAt { get; } = dueAt;
        public long Sequence { get; } = sequence;
        public Action Callback { get; } = callback;

        public void Dispose() => owner.Cancel(this);
    }
}
