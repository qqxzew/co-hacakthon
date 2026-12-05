using System.Buffers.Text;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Tests.Game;
using Hacek.Api.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Tests.Rooms;

/// <summary>An IContentCatalog over a fixed snapshot (no Postgres, no content slice).</summary>
public sealed class FixedContentCatalog(ContentSnapshot? snapshot = null) : IContentCatalog
{
    public ContentSnapshot Snapshot { get; } = snapshot ?? TestKit.EmptyContent();

    public ValueTask<ContentSnapshot> GetAsync(CancellationToken ct) => ValueTask.FromResult(Snapshot);

    public void Invalidate() { }
}

public sealed class RoomRegistryTests : IAsyncLifetime
{
    private readonly FakeClock _clock = new(TestKit.LessonStart);
    private readonly RecordingRoomOutput _output = new();
    private readonly InMemorySnapshotStore _snapshots;
    private readonly RoomRegistry _registry;

    public RoomRegistryTests()
    {
        _snapshots = new InMemorySnapshotStore(_clock);
        var options = Options.Create(new GameOptions { PublicBaseUrl = "https://hacek.example/" });
        var factory = new RoomFactory(_clock, new FakeTimerFactory(_clock), _output, _snapshots, new TestEngine(), options,
            NullLoggerFactory.Instance);
        _registry = new RoomRegistry(factory, new FixedContentCatalog(), _snapshots, new SingleReplicaLease(), _clock, options,
            NullLogger<RoomRegistry>.Instance);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _registry.DisposeAsync();

    private static CreateRoom Request() => new(8, 20, TrapsEnabled: true, Sound: false, DpaAccepted: true);

    [Fact]
    public async Task Create_returns_code_tokens_and_join_url()
    {
        var created = await _registry.CreateAsync(Request(), CancellationToken.None);

        Assert.True(RoomTokens.IsValidCode(created.Code));
        Assert.Equal($"https://hacek.example/play/{created.Code}", created.JoinUrl);
        foreach (var token in new[] { created.HostToken, created.TeacherToken })
        {
            Assert.Equal(22, token.Length);
            Assert.Equal(16, Base64Url.DecodeFromChars(token).Length);
        }
        Assert.NotEqual(created.HostToken, created.TeacherToken);
        Assert.Equal(1, _registry.Count);
        Assert.Equal(created.Code, _registry.TryGet(created.Code)?.Code);
    }

    [Fact]
    public async Task Create_writes_a_first_snapshot_with_token_hashes_only()
    {
        var created = await _registry.CreateAsync(Request(), CancellationToken.None);

        var json = await _snapshots.LoadAsync(created.Code, CancellationToken.None);
        Assert.NotNull(json);
        var text = System.Text.Encoding.UTF8.GetString(json);
        Assert.DoesNotContain(created.HostToken, text, StringComparison.Ordinal);
        Assert.DoesNotContain(created.TeacherToken, text, StringComparison.Ordinal);

        var state = RoomStateJson.Deserialize(json);
        Assert.Equal(created.Code, state.Code);
        Assert.Equal(Phase.Lobby, state.Phase);
        Assert.Equal(new HostSettings(8, 20, true, false), state.Settings);
        Assert.True(RoomTokens.Matches(created.HostToken, state.HostTokenHash));
        Assert.True(RoomTokens.Matches(created.TeacherToken, state.TeacherTokenHash));
        Assert.Equal(TestKit.LessonStart.AddMinutes(180), state.ExpiresAt);
    }

    [Fact]
    public async Task Created_codes_are_unique()
    {
        var codes = new HashSet<string>();
        for (var i = 0; i < 30; i++)
            Assert.True(codes.Add((await _registry.CreateAsync(Request(), CancellationToken.None)).Code));
        Assert.Equal(30, _registry.Count);
    }

    [Fact]
    public async Task Restores_a_room_from_its_snapshot_once_for_concurrent_callers()
    {
        var state = TestKit.NewState(players: 3);
        await _snapshots.SaveAsync(state.Code, RoomStateJson.Serialize(state), state.ExpiresAt, CancellationToken.None);
        Assert.Null(_registry.TryGet(state.Code));

        var rooms = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => _registry.GetOrRestoreAsync(state.Code, CancellationToken.None)));

        var room = Assert.IsType<Room>(rooms[0]);
        Assert.All(rooms, r => Assert.Same(room, r));
        Assert.Equal(state.Code, room.Code);
        Assert.Same(room, _registry.TryGet(state.Code));
        Assert.Equal(1, _registry.Count);
        await room.DrainAsync(); // the loop runs
    }

    [Fact]
    public async Task Unknown_corrupt_or_expired_snapshots_give_null()
    {
        Assert.Null(await _registry.GetOrRestoreAsync("ZZZZZZ", CancellationToken.None));

        await _snapshots.SaveAsync("CCCCCC", "{not json"u8.ToArray(), _clock.UtcNow.AddHours(1), CancellationToken.None);
        Assert.Null(await _registry.GetOrRestoreAsync("CCCCCC", CancellationToken.None));

        // A snapshot stored under another code is not adopted.
        var other = TestKit.NewState();
        await _snapshots.SaveAsync("DDDDDD", RoomStateJson.Serialize(other), other.ExpiresAt, CancellationToken.None);
        Assert.Null(await _registry.GetOrRestoreAsync("DDDDDD", CancellationToken.None));

        // Past its ExpiresAt (the Redis key would be gone already; memory keeps it a little longer here).
        var expired = TestKit.NewState();
        expired.ExpiresAt = _clock.UtcNow.AddSeconds(-1);
        await _snapshots.SaveAsync(expired.Code, RoomStateJson.Serialize(expired), _clock.UtcNow.AddHours(1), CancellationToken.None);
        Assert.Null(await _registry.GetOrRestoreAsync(expired.Code, CancellationToken.None));

        Assert.Equal(0, _registry.Count);
    }

    [Fact]
    public async Task Closed_rooms_are_tombstoned_until_their_expiry_and_their_keys_deleted()
    {
        var created = await _registry.CreateAsync(Request(), CancellationToken.None);
        var code = created.Code;

        _registry.RoomClosed(new RoomClosure(code, Task.CompletedTask));

        Assert.True(_registry.IsEnded(code));
        Assert.Null(_registry.TryGet(code));
        Assert.Null(await _registry.GetOrRestoreAsync(code, CancellationToken.None));
        Assert.Equal(0, _registry.Count);
        await WaitUntil(async () => !await _snapshots.ExistsAsync(code, CancellationToken.None));

        _clock.Advance(TimeSpan.FromMinutes(181));
        Assert.False(_registry.IsEnded(code));
    }

    [Fact]
    public async Task Dispose_keeps_snapshots_for_a_later_restore()
    {
        var created = await _registry.CreateAsync(Request(), CancellationToken.None);

        await _registry.DisposeAsync();

        Assert.Equal(0, _registry.Count);
        Assert.True(await _snapshots.ExistsAsync(created.Code, CancellationToken.None));
    }

    [Fact]
    public async Task Keys_are_deleted_only_after_the_last_snapshot_write_settled()
    {
        var created = await _registry.CreateAsync(Request(), CancellationToken.None);
        var inFlight = new TaskCompletionSource();

        _registry.RoomClosed(new RoomClosure(created.Code, inFlight.Task));
        await Task.Delay(50);
        Assert.True(await _snapshots.ExistsAsync(created.Code, CancellationToken.None)); // a write may still land

        inFlight.SetResult();
        await WaitUntil(async () => !await _snapshots.ExistsAsync(created.Code, CancellationToken.None));
    }

    [Fact]
    public async Task The_frozen_report_outlives_the_room_for_the_linger_only()
    {
        var created = await _registry.CreateAsync(Request(), CancellationToken.None);
        var report = new Hacek.Api.Features.Reports.Report(6, false, [], [], "x", false, DateTimeOffset.UnixEpoch);

        _registry.RoomClosed(new RoomClosure(created.Code, Task.CompletedTask, report, RoomTokens.Hash(created.HostToken)));

        Assert.Same(report, _registry.GetFrozenReport(created.Code, created.HostToken, out var ok));
        Assert.True(ok);
        Assert.NotNull(_registry.GetFrozenReport(created.Code, "wrong-token-0000000000", out var wrong));
        Assert.False(wrong);
        Assert.Null(_registry.GetFrozenReport("ZZZZZZ", created.HostToken, out _));

        _clock.Advance(TimeSpan.FromMinutes(new GameOptions().EndedLingerMinutes));
        Assert.Null(_registry.GetFrozenReport(created.Code, created.HostToken, out _));
    }

    [Fact]
    public async Task Room_limit_refuses_new_rooms()
    {
        var options = Options.Create(new GameOptions { MaxRooms = 2 });
        var factory = new RoomFactory(_clock, new FakeTimerFactory(_clock), _output, _snapshots, new TestEngine(), options,
            NullLoggerFactory.Instance);
        await using var registry = new RoomRegistry(factory, new FixedContentCatalog(), _snapshots, new SingleReplicaLease(), _clock,
            options, NullLogger<RoomRegistry>.Instance);

        var first = await registry.CreateAsync(Request(), CancellationToken.None);
        await registry.CreateAsync(Request(), CancellationToken.None);
        Assert.True(registry.IsFull);
        await Assert.ThrowsAsync<RoomLimitException>(() => registry.CreateAsync(Request(), CancellationToken.None));

        registry.RoomClosed(new RoomClosure(first.Code, Task.CompletedTask));
        Assert.False(registry.IsFull);
        await registry.CreateAsync(Request(), CancellationToken.None);
    }

    [Fact]
    public async Task A_restore_whose_waiters_all_gave_up_does_not_stay_registered()
    {
        var state = TestKit.NewState(players: 2);
        await _snapshots.SaveAsync(state.Code, RoomStateJson.Serialize(state), state.ExpiresAt, CancellationToken.None);
        var gated = new GatedSnapshotStore(_snapshots);
        var options = Options.Create(new GameOptions());
        var factory = new RoomFactory(_clock, new FakeTimerFactory(_clock), _output, gated, new TestEngine(), options,
            NullLoggerFactory.Instance);
        await using var registry = new RoomRegistry(factory, new FixedContentCatalog(), gated, new SingleReplicaLease(), _clock,
            options, NullLogger<RoomRegistry>.Instance);

        using var cts = new CancellationTokenSource();
        var waiting = registry.GetOrRestoreAsync(state.Code, cts.Token);
        await gated.Entered.Task;
        Assert.Equal(1, registry.RestoringCount);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);

        gated.Release.SetResult();
        await WaitUntil(() => Task.FromResult(registry.RestoringCount == 0));
        Assert.NotNull(registry.TryGet(state.Code)); // the restore itself completed and registered the room
    }

    /// <summary>LoadAsync waits for <see cref="Release"/>.</summary>
    private sealed class GatedSnapshotStore(ISnapshotStore inner) : ISnapshotStore
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task SaveAsync(string code, byte[] json, DateTimeOffset expiresAt, CancellationToken ct) => inner.SaveAsync(code, json, expiresAt, ct);

        public async Task<byte[]?> LoadAsync(string code, CancellationToken ct)
        {
            Entered.TrySetResult();
            await Release.Task;
            return await inner.LoadAsync(code, ct);
        }

        public Task<bool> ExistsAsync(string code, CancellationToken ct) => inner.ExistsAsync(code, ct);

        public Task DeleteAsync(string code, CancellationToken ct) => inner.DeleteAsync(code, ct);
    }

    private static async Task WaitUntil(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 200; i++)
        {
            if (await condition())
                return;
            await Task.Delay(10);
        }
        Assert.Fail("Condition not met in time.");
    }
}
