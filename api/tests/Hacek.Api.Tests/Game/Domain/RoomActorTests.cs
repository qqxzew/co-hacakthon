using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Tests.Game.E2E;
using Hacek.Api.Tests.Infrastructure;
using static Hacek.Api.Tests.Infrastructure.RecordingRoomOutput;

namespace Hacek.Api.Tests.Game.Domain;

/// <summary>The Room actor's own mechanics: timer re-arming, snapshot writing, failure handling, connections.</summary>
public sealed class RoomActorTests
{
    private const string Session1 = "00000000-0000-4000-8000-000000000001";
    private const string Session2 = "00000000-0000-4000-8000-000000000002";

    private sealed class Rig : IAsyncDisposable
    {
        public Rig(ITimerFactory? timers = null, ISnapshotStore? store = null, ContentSnapshot? content = null, GameOptions? options = null)
        {
            Options = options ?? TestKit.FastOptions();
            Timers = timers ?? new FakeTimerFactory(Clock);
            Store = store ?? new InMemorySnapshotStore(Clock);
            var state = RoomStateFactory.New("K7M2QX", "host-token-for-tests-00", "teacher-token-for-test",
                new HostSettings(8, 10, true, true), Clock.UtcNow, 7, Options);
            Room = new Room(state, new RoomDeps(Clock, Timers, Out, Store, new TestEngine(), content ?? TestKit.EmptyContent(),
                Options, Lifetime, Logger));
        }

        public FakeClock Clock { get; } = new(TestKit.LessonStart);
        public ITimerFactory Timers { get; }
        public ISnapshotStore Store { get; }
        public GameOptions Options { get; }
        public RecordingRoomOutput Out { get; } = new();
        public RecordingLifetime Lifetime { get; } = new();
        public CapturingLogger Logger { get; } = new();
        public Room Room { get; }

        public FakeTimerFactory Fake => (FakeTimerFactory)Timers;

        /// <summary>Drains first: the loop re-arms its timer only after replying.</summary>
        public async Task AdvanceAsync(TimeSpan by)
        {
            await Room.DrainAsync();
            await Fake.AdvanceAsync(by, () => Room.DrainAsync());
        }

        public async Task<RoomState> StateAsync()
        {
            await Room.DrainAsync();
            return RoomStateJson.Deserialize((await Store.LoadAsync("K7M2QX", CancellationToken.None))!);
        }

        public async ValueTask DisposeAsync()
        {
            if (Lifetime.Closed.Count == 0)
                await Room.DisposeAsync();
        }
    }

    // ───────────────────────── Timer ─────────────────────────

    /// <summary>Timers that fire only when the test says so (also early).</summary>
    private sealed class ManualTimers : ITimerFactory
    {
        private readonly Lock _gate = new();
        private readonly List<Entry> _all = [];

        public IDisposable Schedule(DateTimeOffset dueAt, Action callback)
        {
            var entry = new Entry(dueAt, callback);
            lock (_gate)
                _all.Add(entry);
            return entry;
        }

        public IReadOnlyList<Entry> Active
        {
            get
            {
                lock (_gate)
                    return [.. _all.Where(e => !e.Disposed && !e.Fired)];
            }
        }

        public sealed class Entry(DateTimeOffset dueAt, Action callback) : IDisposable
        {
            public DateTimeOffset DueAt { get; } = dueAt;
            public bool Disposed { get; private set; }
            public bool Fired { get; private set; }

            public void Fire()
            {
                Fired = true;
                callback();
            }

            public void Dispose() => Disposed = true;
        }
    }

    [Fact]
    public async Task A_timer_that_fired_early_is_armed_again_for_the_same_deadline()
    {
        var timers = new ManualTimers();
        var options = TestKit.FastOptions();
        options.SnapshotCoalesceMs = 0;
        await using var rig = new Rig(timers, options: options);
        rig.Room.Start();
        await rig.Room.DrainAsync();
        await rig.Room.SendAsync(new StartVideoCmd());
        await rig.Room.DrainAsync(); // the timer is re-armed after the reply
        var videoEnd = TestKit.LessonStart.AddSeconds(options.VideoSeconds);
        var armed = Assert.Single(timers.Active, e => e.DueAt == videoEnd);

        // The one-shot timer fires 1 ms early (clock step / coarse timer): nothing is due yet.
        rig.Clock.Set(videoEnd.AddMilliseconds(-1));
        armed.Fire();
        await rig.Room.DrainAsync();

        // Still a live timer for the deadline; otherwise the room would hang in video forever.
        Assert.Single(timers.Active, e => e.DueAt == videoEnd);
    }

    // ───────────────────────── Snapshots ─────────────────────────

    /// <summary>Counts writes; can hold every write until released.</summary>
    private sealed class CountingStore(ISnapshotStore inner, bool gated = false) : ISnapshotStore
    {
        private int _saves;

        public int Saves => Volatile.Read(ref _saves);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task SaveAsync(string code, byte[] json, DateTimeOffset expiresAt, CancellationToken ct)
        {
            if (gated)
                await Release.Task;
            await inner.SaveAsync(code, json, expiresAt, ct);
            Interlocked.Increment(ref _saves);
        }

        public Task<byte[]?> LoadAsync(string code, CancellationToken ct) => inner.LoadAsync(code, ct);
        public Task<bool> ExistsAsync(string code, CancellationToken ct) => inner.ExistsAsync(code, ct);
        public Task DeleteAsync(string code, CancellationToken ct) => inner.DeleteAsync(code, ct);
    }

    [Fact]
    public async Task Emoji_never_snapshot_minor_changes_are_coalesced_structural_ones_are_immediate()
    {
        var clock = new FakeClock(TestKit.LessonStart);
        var store = new CountingStore(new InMemorySnapshotStore(clock));
        await using var rig = new Rig(store: store);
        rig.Room.Start();
        var join = await rig.Room.SendAsync(new JoinCmd(new JoinRequest("K7M2QX", Session1, null), "conn-1"));
        await rig.Room.DrainAsync();
        var afterJoin = store.Saves;
        Assert.True(afterJoin >= 1); // a new player is written at once

        for (var i = 0; i < 20; i++)
            rig.Room.Post(new ReactCmd(join.Player.PlayerId, Emoji.Skull));
        await rig.Room.DrainAsync();
        Assert.Equal(afterJoin, store.Saves);

        // A minor change arms the coalescing timer instead of writing.
        await rig.Room.SendAsync(new SetWorldsCmd(join.Player.PlayerId, [World.Gaming]));
        Assert.Equal(rig.Clock.UtcNow.AddMilliseconds(rig.Options.SnapshotCoalesceMs), rig.Fake.NextDue);
        await rig.AdvanceAsync(TimeSpan.FromMilliseconds(rig.Options.SnapshotCoalesceMs));
        Assert.Equal(afterJoin + 1, store.Saves);
        Assert.Equal([World.Gaming], (await rig.StateAsync()).Players[0].Worlds);
    }

    [Fact]
    public async Task A_stalled_snapshot_store_does_not_delay_commands()
    {
        var clock = new FakeClock(TestKit.LessonStart);
        var store = new CountingStore(new InMemorySnapshotStore(clock), gated: true);
        await using var rig = new Rig(store: store);
        rig.Room.Start();

        // Every write hangs, yet the room answers at once.
        var join = await rig.Room.SendAsync(new JoinCmd(new JoinRequest("K7M2QX", Session1, null), "conn-1"))
            .WaitAsync(TimeSpan.FromSeconds(5));
        await rig.Room.SendAsync(new StartVideoCmd()).WaitAsync(TimeSpan.FromSeconds(5));
        var info = await rig.Room.SendAsync(new GetRoomInfoCmd()).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(Phase.Video, info.Phase);
        Assert.Equal(0, store.Saves);

        store.Release.SetResult();
        Assert.Equal(join.Player.PlayerId, (await rig.StateAsync()).Players[0].PlayerId);
        Assert.Equal(Phase.Video, (await rig.StateAsync()).Phase); // latest state wins
    }

    // ───────────────────────── Failures ─────────────────────────

    [Fact]
    public async Task A_tick_that_keeps_failing_backs_off_and_cuts_the_quiz_to_the_reveal()
    {
        // No playable scenario: every round start throws (a content bug, not a rule violation).
        await using var rig = new Rig();
        rig.Room.Start();
        await rig.Room.SendAsync(new JoinCmd(new JoinRequest("K7M2QX", Session1, null), "conn-1"));
        await rig.Room.SendAsync(new StartQuizCmd());

        await rig.AdvanceAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(Phase.Reveal, (await rig.StateAsync()).Phase);
        Assert.Contains(rig.Out.HostEvents(), e => e.Payload is PhaseChanged { Phase: Phase.Reveal });
        // A handful of error lines, not one per 100 ms.
        Assert.InRange(rig.Logger.Lines.Count(l => l.Contains("failed with", StringComparison.Ordinal)), 1, 3);
    }

    // ───────────────────────── Connections ─────────────────────────

    [Fact]
    public async Task A_disconnect_that_overtook_its_queued_join_still_marks_the_player_offline()
    {
        await using var rig = new Rig();
        rig.Room.Start();
        await rig.Room.SendAsync(new JoinCmd(new JoinRequest("K7M2QX", Session1, null), "conn-1"));
        await rig.Room.SendAsync(new JoinCmd(new JoinRequest("K7M2QX", Session2, null), "conn-2"));

        // The hub saw no map entry yet (the Join was still queued) and posts the disconnect without a player id.
        rig.Room.Post(new DisconnectedCmd("conn-2", ConnectionRole.Player, null));
        var state = await rig.StateAsync();
        Assert.True(state.Players[0].Connected);
        Assert.False(state.Players[1].Connected);
    }

    [Fact]
    public async Task A_player_over_the_connection_cap_loses_the_oldest_connection()
    {
        await using var rig = new Rig();
        rig.Room.Start();
        var cap = rig.Options.MaxConnectionsPerPlayer;
        string? playerId = null;
        for (var i = 0; i <= cap; i++)
            playerId = (await rig.Room.SendAsync(new JoinCmd(new JoinRequest("K7M2QX", Session1, null), $"tab-{i}"))).Player.PlayerId;

        var detached = Assert.Single(rig.Out.Log, s => s.Target == Target.DetachConnection);
        Assert.Equal("tab-0", detached.Key);
        Assert.Equal(playerId, detached.PlayerId);

        // The evicted tab no longer counts: closing every live one marks the player offline.
        for (var i = 1; i <= cap; i++)
            rig.Room.Post(new DisconnectedCmd($"tab-{i}", ConnectionRole.Player, playerId));
        Assert.False((await rig.StateAsync()).Players[0].Connected);
    }
}
