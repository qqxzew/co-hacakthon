using System.Net;
using System.Net.Http.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Tests.Rooms;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using StackExchange.Redis;

namespace Hacek.Api.Tests.Replicas;

/// <summary>
/// Two api replicas in one process sharing the local Redis (lease, command bus, backplane, snapshots), like two
/// pods behind a non-sticky ingress. Each test returns early when Redis is not reachable.
/// </summary>
public sealed class MultiReplicaTests
{
    private int _sessions;

    private string NewSession() => $"00000000-0000-4000-8000-{Interlocked.Increment(ref _sessions):D12}";

    private static async Task<RoomCreated> CreateRoomAsync(ReplicaTestHost replica)
    {
        using var http = replica.CreateClient();
        var response = await http.PostAsJsonAsync("/api/rooms", new CreateRoom(8, 10, true, true, true), HacekJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RoomCreated>(HacekJson.Options))!;
    }

    private static async Task CleanupAsync(IConnectionMultiplexer redis, string code) =>
        await redis.GetDatabase().KeyDeleteAsync(
            [RoomKeys.State(code), RoomKeys.Owner(code), RoomKeys.Ended(code), RoomKeys.Commands(code)]);

    [Fact]
    public async Task Hub_calls_and_room_reads_on_a_non_owner_replica_run_on_the_owner()
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        await using var a = await ReplicaTestHost.TryStartAsync("test-a-" + id);
        if (a is null)
            return;
        await using var b = (await ReplicaTestHost.TryStartAsync("test-b-" + id))!;
        var room = await CreateRoomAsync(a);
        try
        {
            Assert.NotNull(a.Registry.TryGet(room.Code));
            Assert.Equal(a.ReplicaId, await b.Lease.GetOwnerAsync(room.Code, CancellationToken.None));

            // Host on B: HostJoin runs on A; the resync (PhaseChanged) reaches B's connection over the backplane.
            var host = await b.ConnectAsync(ConnectionRole.Host);
            var state = await host.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), room.Code, room.HostToken);
            Assert.Equal(room.Code, state.Code);
            Assert.Equal(Phase.Lobby, state.Phase);
            await host.WaitForAsync(nameof(IHostClient.PhaseChanged));
            Assert.Null(b.Registry.TryGet(room.Code)); // never a second instance

            // Wrong token is rejected with the exact wire code, as on the owner.
            var intruder = await b.ConnectAsync(ConnectionRole.Host);
            var refused = await Assert.ThrowsAsync<HubException>(() =>
                intruder.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), room.Code, "not-the-host-token-000"));
            Assert.Equal("badToken", refused.Message);

            // Players on both replicas; the one on B joins through A, events from A reach both.
            var session = NewSession();
            var onB = await b.ConnectAsync(ConnectionRole.Player);
            var joined = await onB.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, session, null));
            await onB.WaitForAsync(nameof(IPlayerClient.PhaseChanged));
            var onA = await a.ConnectAsync(ConnectionRole.Player);
            await onA.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, NewSession(), null));
            await host.WaitForNthAsync<PlayerPublic>(nameof(IHostClient.PlayerJoined), 2);
            Assert.True(a.Remote.RemoteConnectionCount >= 2); // the host and the player on B

            // In-room calls from B: identity and rules are the owner's.
            var reroll = await onB.Connection.InvokeAsync<RerollNickResult>(nameof(IPlayerHub.RerollNick));
            Assert.Equal(2, reroll.RerollsLeft);
            var notHost = await Assert.ThrowsAsync<HubException>(() => onB.Connection.InvokeAsync(nameof(IHostHub.StartVideo)));
            Assert.Equal("invalid", notHost.Message);

            // Host command from B → room on A → PhaseChanged to everyone, on both replicas.
            await host.Connection.InvokeAsync(nameof(IHostHub.StartVideo));
            await onB.WaitForNthAsync<PhaseChanged>(nameof(IPlayerClient.PhaseChanged), 2);
            await onA.WaitForNthAsync<PhaseChanged>(nameof(IPlayerClient.PhaseChanged), 2);

            // REST read on B is answered by A.
            using var http = b.CreateClient();
            var info = await http.GetFromJsonAsync<RoomInfo>($"/api/rooms/{room.Code}", HacekJson.Options);
            Assert.Equal(new RoomInfo(room.Code, Phase.Video, 2, true), info);

            // Resume on B with the same session (new connection): same player.
            await onB.DisposeAsync();
            var again = await b.ConnectAsync(ConnectionRole.Player);
            var resumed = await again.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, session, null));
            Assert.True(resumed.Resumed);
            Assert.Equal(joined.Player.PlayerId, resumed.Player.PlayerId);

            // Kick from B: the kicked connection on B can't come back on the same socket.
            await host.Connection.InvokeAsync(nameof(IHostHub.Kick), joined.Player.PlayerId);
            var kicked = await Assert.ThrowsAsync<HubException>(() =>
                again.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, NewSession(), null)));
            Assert.Equal("kicked", kicked.Message);

            await again.DisposeAsync();
            await onA.DisposeAsync();
            await intruder.DisposeAsync();
            await host.DisposeAsync();
            await WaitUntilAsync(() => a.Remote.RemoteConnectionCount == 0);
        }
        finally
        {
            await CleanupAsync(a.Redis, room.Code);
        }
    }

    [Fact]
    public async Task Ended_room_answers_room_ended_on_every_replica()
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        await using var a = await ReplicaTestHost.TryStartAsync("test-a-" + id);
        if (a is null)
            return;
        await using var b = (await ReplicaTestHost.TryStartAsync("test-b-" + id))!;
        var room = await CreateRoomAsync(a);
        try
        {
            var host = await b.ConnectAsync(ConnectionRole.Host);
            await host.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), room.Code, room.HostToken);
            await host.Connection.InvokeAsync(nameof(IHostHub.EndLesson));
            await WaitUntilAsync(() => a.Registry.IsEnded(room.Code));

            var late = await b.ConnectAsync(ConnectionRole.Player);
            var ended = await Assert.ThrowsAsync<HubException>(() =>
                late.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, NewSession(), null)));
            Assert.Equal("roomEnded", ended.Message);
            var stillHost = await Assert.ThrowsAsync<HubException>(() => host.Connection.InvokeAsync(nameof(IHostHub.StartVideo)));
            Assert.Equal("roomEnded", stillHost.Message);

            using var http = b.CreateClient();
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/rooms/{room.Code}")).StatusCode);
            await WaitUntilAsync(async () => !await a.Redis.GetDatabase().KeyExistsAsync(RoomKeys.State(room.Code)));
            Assert.True(await a.Redis.GetDatabase().KeyExistsAsync(RoomKeys.Ended(room.Code)));

            await late.DisposeAsync();
            await host.DisposeAsync();
        }
        finally
        {
            await CleanupAsync(a.Redis, room.Code);
        }
    }

    [Fact]
    public async Task Graceful_shutdown_snapshots_releases_and_another_replica_restores_the_room()
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        await using var a = await ReplicaTestHost.TryStartAsync("test-a-" + id);
        if (a is null)
            return;
        await using var b = (await ReplicaTestHost.TryStartAsync("test-b-" + id))!;
        var room = await CreateRoomAsync(a);
        try
        {
            var session = NewSession();
            var player = await a.ConnectAsync(ConnectionRole.Player);
            var joined = await player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, session, null));
            var closed = new TaskCompletionSource();
            player.Connection.Closed += _ =>
            {
                closed.TrySetResult();
                return Task.CompletedTask;
            };
            // The host sits on B and reached the room on A through the bus.
            var host = await b.ConnectAsync(ConnectionRole.Host);
            await host.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), room.Code, room.HostToken);
            var hostClosed = new TaskCompletionSource();
            host.Connection.Closed += _ =>
            {
                hostClosed.TrySetResult();
                return Task.CompletedTask;
            };

            await a.StopAsync(); // SIGTERM

            // A closed its connections, wrote the final snapshot and released the lease.
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(0, a.Live.Count);
            Assert.Equal(0, a.Registry.Count);
            var db = b.Redis.GetDatabase();
            Assert.True(await db.KeyExistsAsync(RoomKeys.State(room.Code)));
            Assert.NotEqual(a.ReplicaId, await b.Lease.GetOwnerAsync(room.Code, CancellationToken.None));

            // B takes the room over (handoff, or the first command for it) and the player resumes there.
            var restored = await b.Registry.GetOrRestoreAsync(room.Code, CancellationToken.None);
            Assert.NotNull(restored);
            Assert.Equal(b.ReplicaId, await b.Lease.GetOwnerAsync(room.Code, CancellationToken.None));
            var back = await b.ConnectAsync(ConnectionRole.Player);
            var resumed = await back.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, session, null));
            Assert.True(resumed.Resumed);
            Assert.Equal(joined.Player.PlayerId, resumed.Player.PlayerId);

            // The host connection on B is unknown to the restored room: its next call closes it, the client
            // reconnects and joins again, and B (now the owner) serves it locally.
            var stale = await Assert.ThrowsAsync<HubException>(() => host.Connection.InvokeAsync(nameof(IHostHub.StartVideo)));
            Assert.Equal("invalid", stale.Message);
            await hostClosed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var rejoined = await b.ConnectAsync(ConnectionRole.Host);
            var state = await rejoined.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), room.Code, room.HostToken);
            Assert.Single(state.Players);
            await rejoined.Connection.InvokeAsync(nameof(IHostHub.StartVideo));
            await back.WaitForNthAsync<PhaseChanged>(nameof(IPlayerClient.PhaseChanged), 2);

            await rejoined.DisposeAsync();
            await host.DisposeAsync();
            await back.DisposeAsync();
            await player.DisposeAsync();
        }
        finally
        {
            await CleanupAsync(b.Redis, room.Code);
        }
    }

    [Fact]
    public async Task A_replica_that_lost_the_lease_evicts_the_room_and_cannot_overwrite_the_new_owners_snapshot()
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        await using var a = await ReplicaTestHost.TryStartAsync("test-a-" + id);
        if (a is null)
            return;
        var room = await CreateRoomAsync(a);
        var db = a.Redis.GetDatabase();
        try
        {
            var player = await a.ConnectAsync(ConnectionRole.Player);
            await player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, NewSession(), null));
            var closed = new TaskCompletionSource();
            player.Connection.Closed += _ =>
            {
                closed.TrySetResult();
                return Task.CompletedTask;
            };
            var before = (byte[]?)await db.StringGetAsync(RoomKeys.State(room.Code));

            // Partition: the lease expired and another replica took the room.
            await db.StringSetAsync(RoomKeys.Owner(room.Code), "test-other-" + id);
            await a.Lease.RenewAllAsync(CancellationToken.None);

            Assert.Null(a.Registry.TryGet(room.Code));
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5)); // its client rejoins through the new owner
            await Task.Delay(200);
            Assert.Equal(before, (byte[]?)await db.StringGetAsync(RoomKeys.State(room.Code)));
            await player.DisposeAsync();
        }
        finally
        {
            await CleanupAsync(a.Redis, room.Code);
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition) => await WaitUntilAsync(() => Task.FromResult(condition()));

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!await condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Condition not met.");
            await Task.Delay(20);
        }
    }
}
