using System.Reflection;
using System.Text.Json;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Tests.Game;
using Hacek.Api.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Hacek.Api.Tests.Rooms;

/// <summary>A local restore that loses the lease race forwards to the winner instead of answering not-found, and a
/// slow (connected) Redis never makes a non-owner claim a room.</summary>
public sealed class LeaseRaceTests
{
    private readonly FakeClock _clock = new(TestKit.LessonStart);
    private readonly InMemorySnapshotStore _snapshots;

    public LeaseRaceTests() => _snapshots = new InMemorySnapshotStore(_clock);

    private RoomRegistry Registry(IRoomLease lease)
    {
        var options = Options.Create(new GameOptions());
        var factory = new RoomFactory(_clock, new FakeTimerFactory(_clock), new RecordingRoomOutput(), _snapshots, new TestEngine(),
            options, NullLoggerFactory.Instance);
        return new RoomRegistry(factory, new FixedContentCatalog(), _snapshots, lease, _clock, options, NullLogger<RoomRegistry>.Instance);
    }

    private async Task<RoomState> SnapshotAsync()
    {
        var state = TestKit.NewState(players: 2);
        await _snapshots.SaveAsync(state.Code, RoomStateJson.Serialize(state), state.ExpiresAt, CancellationToken.None);
        return state;
    }

    [Fact]
    public async Task Lookup_tells_a_lease_held_elsewhere_apart_from_a_missing_room()
    {
        var state = await SnapshotAsync();
        await using var taken = Registry(new TakenLease());
        var lookup = await taken.LookupAsync(state.Code, CancellationToken.None);
        Assert.Null(lookup.Room);
        Assert.True(lookup.OwnedElsewhere);
        Assert.Null(taken.TryGet(state.Code));

        await using var free = Registry(new SingleReplicaLease());
        Assert.Equal(RoomLookup.Missing, await free.LookupAsync("ZZZZZZ", CancellationToken.None));
        Assert.NotNull((await free.LookupAsync(state.Code, CancellationToken.None)).Room);
    }

    [Fact]
    public async Task A_lost_restore_race_rereads_the_owner_and_forwards()
    {
        var state = await SnapshotAsync();
        await using var registry = Registry(new TakenLease());
        var info = new RoomInfo(state.Code, Phase.Lobby, 2, true);
        // First owner read: free (the winner had not written its lease yet). Second: the winner answers.
        var bus = new ScriptedBus(RemoteReply.NotOwned, RemoteReply.Ok(JsonSerializer.SerializeToElement(info, HacekJson.Options)));

        var (remote, room) = await bus.QueryOrRestoreAsync<RoomInfo>(registry, state.Code, HubCallCodec.RoomInfoQuery, null,
            CancellationToken.None);

        Assert.True(remote.Forwarded);
        Assert.Equal(info, remote.Value);
        Assert.Null(room);
        Assert.Equal(2, bus.Calls);
    }

    [Fact]
    public async Task A_missing_room_is_not_retried()
    {
        await using var registry = Registry(new SingleReplicaLease());
        var bus = new ScriptedBus(RemoteReply.NotOwned);
        var (remote, room) = await bus.QueryOrRestoreAsync<RoomInfo>(registry, "ZZZZZZ", HubCallCodec.RoomInfoQuery, null,
            CancellationToken.None);
        Assert.False(remote.Forwarded);
        Assert.Null(room);
        Assert.Equal(1, bus.Calls);
    }

    [Fact]
    public async Task A_slow_connected_redis_never_grants_the_lease_and_reports_the_owner_as_unknown()
    {
        var redis = HangingRedis.Create();
        await using var lease = new RedisRoomLease(redis, new ReplicaIdentity("test-slow"), NullLogger<RedisRoomLease>.Instance);

        Assert.False(await lease.TryAcquireAsync("K7M2QX", CancellationToken.None));
        Assert.False(lease.Holds("K7M2QX"));
        await Assert.ThrowsAsync<LeaseUnknownException>(() => lease.GetOwnerAsync("K7M2QX", CancellationToken.None));
    }

    /// <summary>Another replica holds every lease.</summary>
    private sealed class TakenLease : IRoomLease
    {
        public string ReplicaId => "test-loser";

        public event Action<string>? Lost
        {
            add { }
            remove { }
        }

        public Task<bool> TryAcquireAsync(string code, CancellationToken ct) => Task.FromResult(false);

        public Task ReleaseAsync(string code, CancellationToken ct) => Task.CompletedTask;

        public Task<string?> GetOwnerAsync(string code, CancellationToken ct) => Task.FromResult<string?>("test-winner");

        public bool Holds(string code) => false;

        public Task MarkEndedAsync(string code, DateTimeOffset until, CancellationToken ct) => Task.CompletedTask;

        public Task<TimeSpan?> EndedForAsync(string code, CancellationToken ct) => Task.FromResult<TimeSpan?>(null);

        public void StopRenewing()
        {
        }
    }

    /// <summary>An active bus answering with the scripted replies in order (the last one repeats).</summary>
    private sealed class ScriptedBus(params RemoteReply[] replies) : ICommandBus
    {
        public int Calls { get; private set; }

        public bool IsActive => true;

        public Task<RemoteReply> SendAsync(string code, RemoteRequest request, CancellationToken ct) =>
            Task.FromResult(replies[Math.Min(Calls++, replies.Length - 1)]);

        public void Post(string code, RemoteRequest request)
        {
        }
    }

    /// <summary>A connected multiplexer whose every database call never completes (a latency spike past the
    /// lease's per-call budget).</summary>
    public class HangingRedis : DispatchProxy
    {
        private object? _database;

        public static IConnectionMultiplexer Create()
        {
            var redis = DispatchProxy.Create<IConnectionMultiplexer, HangingRedis>();
            ((HangingRedis)(object)redis)._database = DispatchProxy.Create<IDatabase, HangingRedis>();
            return redis;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(targetMethod);
            if (targetMethod.Name == "get_IsConnected")
                return true;
            if (targetMethod.Name == nameof(IConnectionMultiplexer.GetDatabase))
                return _database;
            var type = targetMethod.ReturnType;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var source = Activator.CreateInstance(typeof(TaskCompletionSource<>).MakeGenericType(type.GetGenericArguments()))!;
                return source.GetType().GetProperty(nameof(TaskCompletionSource<int>.Task))!.GetValue(source);
            }
            if (type == typeof(Task))
                return new TaskCompletionSource().Task;
            return type.IsValueType ? Activator.CreateInstance(type) : null;
        }
    }
}
