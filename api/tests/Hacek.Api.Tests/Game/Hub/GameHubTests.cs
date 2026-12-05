using System.Net.Http.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Tests.Rooms;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace Hacek.Api.Tests.Game.Hub;

/// <summary>Hub shape validation, caller resolution and rate limiting through a real SignalR client.
/// Nothing here depends on the room's command handlers.</summary>
public sealed class GameHubTests : IAsyncLifetime
{
    private const string Session = "00000000-0000-4000-8000-000000000001";
    private RoomTestHost _host = null!;

    public async Task InitializeAsync() => _host = await RoomTestHost.StartAsync();

    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>The wire code of a rejected invocation (realtime.ts: the HubException message is exactly the code).</summary>
    public static async Task<string> RejectionAsync(Func<Task> call)
    {
        var ex = await Assert.ThrowsAsync<HubException>(call);
        return ex.Message;
    }

    private async Task<RoomCreated> CreateRoomAsync()
    {
        using var http = _host.CreateClient();
        var response = await http.PostAsJsonAsync("/api/rooms", new CreateRoom(8, 10, true, true, true), HacekJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RoomCreated>(HacekJson.Options))!;
    }

    [Theory]
    [InlineData("K7M2Q")]
    [InlineData("K7M2QI")]
    [InlineData("")]
    [InlineData("ZZZZZZ")]
    public async Task Join_unknown_or_malformed_code_is_room_not_found(string code)
    {
        await using var player = await _host.ConnectAsync(ConnectionRole.Player);

        Assert.Equal("roomNotFound", await RejectionAsync(() =>
            player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(code, Session, null))));
    }

    [Fact]
    public async Task Join_and_host_join_on_a_closed_room_are_room_ended()
    {
        var created = await CreateRoomAsync();
        var room = _host.Registry.TryGet(created.Code)!;
        _host.Registry.RoomClosed(new RoomClosure(created.Code, Task.CompletedTask));
        await room.DisposeAsync();
        await using var player = await _host.ConnectAsync(ConnectionRole.Player);
        await using var host = await _host.ConnectAsync(ConnectionRole.Host);

        Assert.Equal("roomEnded", await RejectionAsync(() =>
            player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(created.Code, Session, null))));
        Assert.Equal("roomEnded", await RejectionAsync(() =>
            host.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), created.Code, created.HostToken)));
    }

    [Fact]
    public async Task Join_with_malformed_session_or_teacher_token_is_invalid()
    {
        var created = await CreateRoomAsync();
        await using var player = await _host.ConnectAsync(ConnectionRole.Player);

        Assert.Equal("invalid", await RejectionAsync(() =>
            player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(created.Code, "not-a-uuid", null))));
        Assert.Equal("invalid", await RejectionAsync(() =>
            player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(created.Code, Session, new string('t', 65)))));
        // Shape is checked before the code.
        Assert.Equal("invalid", await RejectionAsync(() =>
            player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest("bad", "not-a-uuid", null))));
    }

    [Fact]
    public async Task Host_join_malformed_code_or_token()
    {
        await using var host = await _host.ConnectAsync(ConnectionRole.Host);

        Assert.Equal("roomNotFound", await RejectionAsync(() =>
            host.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), "nope", "token")));
        Assert.Equal("roomNotFound", await RejectionAsync(() =>
            host.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), "ZZZZZZ", "token")));
        Assert.Equal("invalid", await RejectionAsync(() =>
            host.Connection.InvokeAsync<HostState>(nameof(IHostHub.HostJoin), "ZZZZZZ", new string('t', 65))));
    }

    [Fact]
    public async Task Player_methods_before_join_are_invalid()
    {
        var calls = new Func<HubConnection, Task>[]
        {
            c => c.InvokeAsync<RerollNickResult>(nameof(IPlayerHub.RerollNick)),
            c => c.InvokeAsync<SetAvatarResult>(nameof(IPlayerHub.SetAvatar), new SkinChoice("default-1")),
            c => c.InvokeAsync(nameof(IPlayerHub.SetWorlds), new List<World> { World.Gaming }),
            c => c.InvokeAsync<AnswerAck>(nameof(IPlayerHub.Answer), "r1", new TapAnswer("z1")),
            c => c.InvokeAsync<VerifyResult>(nameof(IPlayerHub.Verify), "r1", null),
            c => c.InvokeAsync<AskFriendResult>(nameof(IPlayerHub.AskFriend), "r1"),
            c => c.InvokeAsync<RespondAskResult>(nameof(IPlayerHub.RespondAsk), "a1", false),
            c => c.InvokeAsync<ChestItem>(nameof(IPlayerHub.OpenChest), "c1", 0),
            c => c.InvokeAsync<BuyResult>(nameof(IPlayerHub.Buy), ShopItemId.Shield),
            c => c.InvokeAsync<ProbeActionResult>(nameof(IPlayerHub.ProbeAction), "pr1", ProbeAction.Dismiss),
            c => c.InvokeAsync(nameof(IPlayerHub.HelpRequest)),
        };

        // Fresh connection per call: eleven calls on one would hit the rate limit (burst 10).
        foreach (var call in calls)
        {
            await using var player = await _host.ConnectAsync(ConnectionRole.Player);
            Assert.Equal("invalid", await RejectionAsync(() => call(player.Connection)));
        }
    }

    [Fact]
    public async Task Host_methods_before_host_join_are_invalid_and_never_rate_limited()
    {
        await using var host = await _host.ConnectAsync(ConnectionRole.Host);
        var c = host.Connection;
        var methods = new[]
        {
            nameof(IHostHub.StartVideo), nameof(IHostHub.StartQuiz), nameof(IHostHub.Pause), nameof(IHostHub.Resume),
            nameof(IHostHub.SkipRound), nameof(IHostHub.RevealNow), nameof(IHostHub.StartWarm), nameof(IHostHub.EndLesson),
        };

        for (var i = 0; i < 2; i++)
        {
            foreach (var method in methods)
                Assert.Equal("invalid", await RejectionAsync(() => c.InvokeAsync(method)));
        }
        Assert.Equal("invalid", await RejectionAsync(() => c.InvokeAsync(nameof(IHostHub.Kick), "p1")));
        Assert.Equal("invalid", await RejectionAsync(() => c.InvokeAsync(nameof(IHostHub.Kick), "bad id!")));
    }

    [Fact]
    public async Task Malformed_arguments_are_invalid()
    {
        await using var player = await _host.ConnectAsync(ConnectionRole.Player);
        var c = player.Connection;

        Assert.Equal("invalid", await RejectionAsync(() => c.InvokeAsync<AnswerAck>(nameof(IPlayerHub.Answer), "bad id", new TapAnswer("z1"))));
        Assert.Equal("invalid", await RejectionAsync(() => c.InvokeAsync<AnswerAck>(nameof(IPlayerHub.Answer), "r1", new BetAnswer("o1", 101))));
        Assert.Equal("invalid", await RejectionAsync(() => c.InvokeAsync<ChestItem>(nameof(IPlayerHub.OpenChest), "c1", 3)));
        Assert.Equal("invalid", await RejectionAsync(() =>
            c.InvokeAsync(nameof(IPlayerHub.SetWorlds), new List<World> { World.Sms, World.Sms })));
    }

    [Fact]
    public async Task Player_calls_are_rate_limited_per_connection()
    {
        await using var player = await _host.ConnectAsync(ConnectionRole.Player);
        await using var other = await _host.ConnectAsync(ConnectionRole.Player);

        var codes = new List<string>();
        for (var i = 0; i < 11; i++)
            codes.Add(await RejectionAsync(() => player.Connection.InvokeAsync<RerollNickResult>(nameof(IPlayerHub.RerollNick))));

        Assert.All(codes.Take(10), code => Assert.Equal("invalid", code));
        Assert.Equal("rateLimited", codes[10]);
        Assert.Equal("rateLimited", await RejectionAsync(() =>
            player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest("ZZZZZZ", Session, null))));
        Assert.Equal("invalid", await RejectionAsync(() => other.Connection.InvokeAsync(nameof(IPlayerHub.HelpRequest))));
    }

    [Fact]
    public async Task Emoji_spam_never_rate_limits_gameplay_calls()
    {
        var created = await CreateRoomAsync();
        await using var player = await _host.ConnectAsync(ConnectionRole.Player);
        await player.Connection.InvokeAsync<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(created.Code, Session, null));

        for (var i = 0; i < 30; i++)
            await player.Connection.InvokeAsync(nameof(IPlayerHub.React), Emoji.Fire);
        // React has its own bucket: the gameplay bucket (burst 10, one token spent on Join) is untouched.
        for (var i = 0; i < 3; i++)
            await player.Connection.InvokeAsync<RerollNickResult>(nameof(IPlayerHub.RerollNick));
        for (var i = 0; i < 5; i++)
            await player.Connection.InvokeAsync(nameof(IPlayerHub.HelpRequest));
    }

    [Fact]
    public async Task React_never_rejects()
    {
        await using var player = await _host.ConnectAsync(ConnectionRole.Player);

        for (var i = 0; i < 15; i++)
            await player.Connection.InvokeAsync(nameof(IPlayerHub.React), Emoji.Fire);
    }

    [Fact]
    public async Task Disconnect_forgets_the_connection()
    {
        var player = await _host.ConnectAsync(ConnectionRole.Player);
        await player.Connection.InvokeAsync(nameof(IPlayerHub.React), Emoji.Laugh);

        await player.DisposeAsync();

        Assert.Equal(0, _host.Connections.Count);
    }
}
