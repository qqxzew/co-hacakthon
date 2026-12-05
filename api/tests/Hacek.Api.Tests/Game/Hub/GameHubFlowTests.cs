using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Tests.Contract;
using Hacek.Api.Tests.Rooms;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace Hacek.Api.Tests.Game.Hub;

/// <summary>Hub ↔ room end to end through a real SignalR client: joins, resync on Join/HostJoin, roles, kick,
/// lesson end, and the hub error conformance against contracts/fixtures/hub-errors.json.</summary>
public sealed class GameHubFlowTests : IAsyncLifetime
{
    private static readonly IReadOnlyDictionary<string, string[]> AllowedCodes = LoadHubErrors();

    private RoomTestHost _host = null!;
    private int _sessions;

    public async Task InitializeAsync() => _host = await RoomTestHost.StartAsync(fastRateLimit: true);

    public async Task DisposeAsync() => await _host.DisposeAsync();

    private static Dictionary<string, string[]> LoadHubErrors()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Fixtures.Dir, "hub-errors.json")));
        return doc.RootElement.GetProperty("methods").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(v => v.GetString()!).ToArray());
    }

    private string NewSession() => $"00000000-0000-4000-8000-{Interlocked.Increment(ref _sessions):D12}";

    private async Task<RoomCreated> CreateRoomAsync(bool traps = true)
    {
        using var http = _host.CreateClient();
        var response = await http.PostAsJsonAsync("/api/rooms", new CreateRoom(8, 10, traps, true, true), HacekJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RoomCreated>(HacekJson.Options))!;
    }

    private async Task<(HubClient Client, HostState State)> HostAsync(RoomCreated room)
    {
        var host = await _host.ConnectAsync(ConnectionRole.Host);
        var state = await host.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), room.Code, room.HostToken);
        await host.WaitForAsync(nameof(IHostClient.PhaseChanged));
        return (host, state);
    }

    private async Task<(HubClient Client, JoinResult Result)> PlayerAsync(RoomCreated room, string? session = null, string? teacherToken = null)
    {
        var player = await _host.ConnectAsync(ConnectionRole.Player);
        var result = await player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join),
            new JoinRequest(room.Code, session ?? NewSession(), teacherToken));
        await player.WaitForAsync(nameof(IPlayerClient.PhaseChanged));
        return (player, result);
    }

    [Fact(Skip = RoomTestHost.NeedsRoomHandlers)]
    public async Task Host_join_then_player_join_resync_and_lobby_events()
    {
        var room = await CreateRoomAsync();

        var (host, state) = await HostAsync(room);
        Assert.Equal(room.Code, state.Code);
        Assert.Equal(Phase.Lobby, state.Phase);
        Assert.Empty(state.Players);
        Assert.Null(state.VideoUrl);
        await host.WaitForAsync(nameof(IHostClient.Leaderboard));
        Assert.Equal(["PhaseChanged", "Leaderboard"], host.EventNames);

        // Lower-case code works; the result carries the room's phase; resync = PhaseChanged, Leaderboard, Inventory
        // (realtime.ts lists Leaderboard and Inventory unconditionally).
        var player = await _host.ConnectAsync(ConnectionRole.Player);
        var joined = await player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join),
            new JoinRequest(room.Code.ToLowerInvariant(), NewSession(), null));
        await player.WaitForAsync(nameof(IPlayerClient.Inventory));
        Assert.False(joined.Resumed);
        Assert.False(joined.IsTeacher);
        Assert.Equal(Phase.Lobby, joined.Phase);
        Assert.Equal(3, joined.RerollsLeft);
        Assert.True(joined.PhotoTile);
        Assert.Equal(["PhaseChanged", "Leaderboard", "Inventory"], player.EventNames);
        Assert.Equal(new PhaseChanged(Phase.Lobby, null), player.Events[0].Payload);

        var announced = await host.WaitForAsync<PlayerPublic>(nameof(IHostClient.PlayerJoined));
        Assert.Equal(joined.Player.PlayerId, announced.PlayerId);
        Assert.Equal(joined.Player.Nick, announced.Nick);

        await player.DisposeAsync();
        await host.DisposeAsync();
    }

    [Fact(Skip = RoomTestHost.NeedsRoomHandlers)]
    public async Task The_resync_is_released_by_the_written_ack_not_by_the_fallback()
    {
        var room = await CreateRoomAsync();
        var player = await _host.ConnectAsync(ConnectionRole.Player);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        await player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, NewSession(), null));
        await player.WaitForAsync(nameof(IPlayerClient.Inventory));
        Assert.True(clock.Elapsed < AfterAck.Fallback, $"resync took {clock.Elapsed}");
        await player.DisposeAsync();
    }

    [Fact(Skip = RoomTestHost.NeedsRoomHandlers)]
    public async Task Reconnect_with_the_same_session_resumes_with_resync()
    {
        var room = await CreateRoomAsync();
        var (host, _) = await HostAsync(room);
        var session = NewSession();
        var (first, joined) = await PlayerAsync(room, session);
        await host.Connection.InvokeAsync(nameof(IHostHub.StartVideo));
        await first.DisposeAsync();

        var (second, resumed) = await PlayerAsync(room, session);

        Assert.True(resumed.Resumed);
        Assert.Equal(joined.Player.PlayerId, resumed.Player.PlayerId);
        Assert.Equal(joined.Player.Nick, resumed.Player.Nick);
        Assert.Equal(Phase.Video, resumed.Phase);
        var phase = Assert.IsType<PhaseChanged>(second.Events[0].Payload);
        Assert.Equal(Phase.Video, phase.Phase);
        Assert.Null(phase.VideoUrl); // videoUrl only to the host

        // A second host connection gets the host resync (videoUrl in video).
        var (host2, state2) = await HostAsync(room);
        Assert.Equal(Phase.Video, state2.Phase);
        Assert.NotNull(Assert.IsType<PhaseChanged>(host2.Events[0].Payload).VideoUrl);

        await second.DisposeAsync();
        await host.DisposeAsync();
        await host2.DisposeAsync();
    }

    [Fact(Skip = RoomTestHost.NeedsRoomHandlers)]
    public async Task Wrong_tokens_are_bad_token()
    {
        var room = await CreateRoomAsync();
        await using var host = await _host.ConnectAsync(ConnectionRole.Host);
        await using var player = await _host.ConnectAsync(ConnectionRole.Player);

        Assert.Equal("badToken", await GameHubTests.RejectionAsync(() =>
            host.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), room.Code, room.TeacherToken)));
        Assert.Equal("badToken", await GameHubTests.RejectionAsync(() =>
            player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, NewSession(), room.HostToken))));

        var (teacher, result) = await PlayerAsync(room, teacherToken: room.TeacherToken);
        Assert.True(result.IsTeacher);
        await teacher.DisposeAsync();
    }

    [Fact(Skip = RoomTestHost.NeedsRoomHandlers)]
    public async Task Roles_do_not_mix()
    {
        var room = await CreateRoomAsync();
        var (host, _) = await HostAsync(room);
        var (player, _) = await PlayerAsync(room);

        Assert.Equal("invalid", await GameHubTests.RejectionAsync(() =>
            host.Connection.InvokeAsync<RerollNickResult>(nameof(IPlayerHub.RerollNick))));
        Assert.Equal("invalid", await GameHubTests.RejectionAsync(() =>
            host.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, NewSession(), null))));
        Assert.Equal("invalid", await GameHubTests.RejectionAsync(() =>
            player.Connection.InvokeAsync(nameof(IHostHub.StartVideo))));
        Assert.Equal("invalid", await GameHubTests.RejectionAsync(() =>
            player.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), room.Code, room.HostToken)));

        await player.DisposeAsync();
        await host.DisposeAsync();
    }

    [Fact(Skip = RoomTestHost.NeedsRoomHandlers)]
    public async Task Kicked_player_gets_kicked_event_then_invalid_then_kicked_on_rejoin()
    {
        var room = await CreateRoomAsync();
        var (host, _) = await HostAsync(room);
        var session = NewSession();
        var (player, joined) = await PlayerAsync(room, session);

        await host.Connection.InvokeAsync(nameof(IHostHub.Kick), joined.Player.PlayerId);

        await player.WaitForAsync(nameof(IPlayerClient.Kicked));
        var left = await host.WaitForAsync<PlayerLeft>(nameof(IHostClient.PlayerLeft));
        Assert.Equal(joined.Player.PlayerId, left.PlayerId);
        Assert.Equal("invalid", await GameHubTests.RejectionAsync(() =>
            player.Connection.InvokeAsync<RerollNickResult>(nameof(IPlayerHub.RerollNick))));
        // Not back within a second on the same socket with a fresh session either.
        Assert.Equal("kicked", await GameHubTests.RejectionAsync(() =>
            player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, NewSession(), null))));

        await using var again = await _host.ConnectAsync(ConnectionRole.Player);
        Assert.Equal("kicked", await GameHubTests.RejectionAsync(() =>
            again.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, session, null))));

        await player.DisposeAsync();
        await host.DisposeAsync();
    }

    [Fact(Skip = RoomTestHost.NeedsRoomHandlers)]
    public async Task End_lesson_closes_the_room_for_everyone()
    {
        var room = await CreateRoomAsync();
        var (host, _) = await HostAsync(room);
        var (player, _) = await PlayerAsync(room);

        await host.Connection.InvokeAsync(nameof(IHostHub.EndLesson)); // PhaseChanged{ended}, then disposed
        var ended = await player.WaitForNthAsync<PhaseChanged>(nameof(IPlayerClient.PhaseChanged), 2);
        Assert.Equal(new PhaseChanged(Phase.Ended, null), ended);
        await WaitUntil(() => _host.Registry.TryGet(room.Code) is null);
        Assert.Equal("roomEnded", await GameHubTests.RejectionAsync(() =>
            player.Connection.InvokeAsync<RerollNickResult>(nameof(IPlayerHub.RerollNick))));
        Assert.Equal("roomEnded", await GameHubTests.RejectionAsync(() => host.Connection.InvokeAsync(nameof(IHostHub.EndLesson))));

        Assert.True(_host.Registry.IsEnded(room.Code));
        Assert.Equal("roomEnded", await GameHubTests.RejectionAsync(() => host.Connection.InvokeAsync(nameof(IHostHub.StartVideo))));
        Assert.Equal("roomEnded", await GameHubTests.RejectionAsync(() =>
            player.Connection.InvokeAsync<RerollNickResult>(nameof(IPlayerHub.RerollNick))));
        await using var late = await _host.ConnectAsync(ConnectionRole.Player);
        Assert.Equal("roomEnded", await GameHubTests.RejectionAsync(() =>
            late.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, NewSession(), null))));
        using var http = _host.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/rooms/{room.Code}")).StatusCode);

        await player.DisposeAsync();
        await host.DisposeAsync();
    }

    /// <summary>Drives every hub method in several room states; every rejection code must be listed for that
    /// method in hub-errors.json, and React never rejects.</summary>
    [Fact(Skip = RoomTestHost.NeedsRoomHandlers)]
    public async Task Every_rejection_code_is_listed_in_hub_errors()
    {
        var room = await CreateRoomAsync();
        var (host, _) = await HostAsync(room);
        var (player, _) = await PlayerAsync(room);
        var seen = new List<(string Method, string Code)>();

        // Host lesson commands only where they can't succeed (a success would change the phase under test).
        async Task Drive(params string[] hostCommands)
        {
            foreach (var (method, call) in Calls(host.Connection, player.Connection, room, hostCommands))
            {
                try
                {
                    await call();
                }
                catch (HubException ex)
                {
                    seen.Add((method, ex.Message));
                }
            }
            // React is fire-and-forget and never rejects.
            await player.Connection.InvokeAsync(nameof(IPlayerHub.React), Emoji.Skull);
        }

        var all = HubMethods.Host.Where(m => m is not (nameof(IHostHub.HostJoin) or nameof(IHostHub.Kick) or nameof(IHostHub.EndLesson))).ToArray();

        await Drive(nameof(IHostHub.Pause), nameof(IHostHub.Resume), nameof(IHostHub.SkipRound),
            nameof(IHostHub.RevealNow), nameof(IHostHub.StartWarm));                                // lobby
        await host.Connection.InvokeAsync(nameof(IHostHub.StartVideo));
        await Drive(nameof(IHostHub.StartVideo), nameof(IHostHub.SkipRound), nameof(IHostHub.RevealNow),
            nameof(IHostHub.StartWarm));                                                           // video
        await host.Connection.InvokeAsync(nameof(IHostHub.Pause));
        await Drive([.. all.Where(m => m != nameof(IHostHub.Resume))]);                           // video, paused
        await host.Connection.InvokeAsync(nameof(IHostHub.Resume));
        await host.Connection.InvokeAsync(nameof(IHostHub.EndLesson));
        await Drive(all);                                                                          // ended

        Assert.NotEmpty(seen);
        foreach (var (method, code) in seen)
            Assert.True(AllowedCodes[method].Contains(code), $"{method} rejected with '{code}', not in hub-errors.json");
        Assert.Contains(seen, s => s.Code == "wrongPhase");
        Assert.Contains(seen, s => s.Code == "roomEnded");

        await player.DisposeAsync();
        await host.DisposeAsync();
    }

    private IEnumerable<(string Method, Func<Task> Call)> Calls(HubConnection host, HubConnection player, RoomCreated room,
        IReadOnlyList<string> hostCommands)
    {
        yield return (nameof(IPlayerHub.Join), async () =>
        {
            await using var fresh = await _host.ConnectAsync(ConnectionRole.Player);
            await fresh.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, NewSession(), null));
        });
        yield return (nameof(IPlayerHub.Join), () => player.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(room.Code, NewSession(), null)));
        yield return (nameof(IPlayerHub.RerollNick), () => player.InvokeAsync<RerollNickResult>(nameof(IPlayerHub.RerollNick)));
        yield return (nameof(IPlayerHub.SetAvatar), () => player.InvokeAsync<SetAvatarResult>(nameof(IPlayerHub.SetAvatar), new SkinChoice("no-such-skin")));
        yield return (nameof(IPlayerHub.SetWorlds), () => player.InvokeAsync(nameof(IPlayerHub.SetWorlds), new List<World> { World.Gaming }));
        yield return (nameof(IPlayerHub.Answer), () => player.InvokeAsync<AnswerAck>(nameof(IPlayerHub.Answer), "r1", new TapAnswer("z1")));
        yield return (nameof(IPlayerHub.Verify), () => player.InvokeAsync<VerifyResult>(nameof(IPlayerHub.Verify), "r1", null));
        yield return (nameof(IPlayerHub.AskFriend), () => player.InvokeAsync<AskFriendResult>(nameof(IPlayerHub.AskFriend), "r1"));
        yield return (nameof(IPlayerHub.RespondAsk), () => player.InvokeAsync<RespondAskResult>(nameof(IPlayerHub.RespondAsk), "a1", false));
        yield return (nameof(IPlayerHub.OpenChest), () => player.InvokeAsync<ChestItem>(nameof(IPlayerHub.OpenChest), "c1", 1));
        yield return (nameof(IPlayerHub.Buy), () => player.InvokeAsync<BuyResult>(nameof(IPlayerHub.Buy), ShopItemId.X2));
        yield return (nameof(IPlayerHub.ProbeAction), () => player.InvokeAsync<ProbeActionResult>(nameof(IPlayerHub.ProbeAction), "pr1", ProbeAction.Comply));
        yield return (nameof(IPlayerHub.HelpRequest), () => player.InvokeAsync(nameof(IPlayerHub.HelpRequest)));
        yield return (nameof(IHostHub.HostJoin), () => host.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), room.Code, "wrong-token"));
        yield return (nameof(IHostHub.Kick), () => host.InvokeAsync(nameof(IHostHub.Kick), "p999"));
        foreach (var command in hostCommands)
            yield return (command, () => host.InvokeAsync(command));
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 300; i++)
        {
            if (condition())
                return;
            await Task.Delay(10);
        }
        Assert.Fail("Condition not met in time.");
    }
}
