using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Rooms;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hacek.Api.Tests.Game.Hub;

public sealed class SignalRRoomOutputTests
{
    private const string Code = "K7M2QX";

    [Fact]
    public async Task A_connection_that_dropped_before_its_join_was_handled_is_not_attached()
    {
        var hub = new RecordingHubContext();
        var map = new ConnectionMap();
        var output = new SignalRRoomOutput(Code, hub, map, NullLogger.Instance);

        map.MarkGone("c1"); // OnDisconnectedAsync ran while the Join was still queued in the room
        map.MarkGone("h1");
        output.AttachPlayer("c1", "p1");
        output.AttachHost("h1");
        output.AttachPlayer("c2", "p2");
        output.Close();
        await output.Completion;

        Assert.Null(map.Get("c1"));
        Assert.Null(map.Get("h1"));
        Assert.DoesNotContain(hub.Calls, c => c.Contains(" c1 ", StringComparison.Ordinal) || c.Contains(" h1 ", StringComparison.Ordinal));
        Assert.Contains("add c2 room:K7M2QX:players", hub.Calls);
    }

    [Fact]
    public async Task Kicked_connections_are_marked_and_one_connection_can_be_detached()
    {
        var hub = new RecordingHubContext();
        var map = new ConnectionMap();
        var output = new SignalRRoomOutput(Code, hub, map, NullLogger.Instance);
        output.AttachPlayer("c1", "p1");
        output.AttachPlayer("c2", "p1");
        output.AttachPlayer("c3", "p2");

        output.DetachConnection("c1", "p1");
        Assert.Null(map.Get("c1"));
        Assert.NotNull(map.Get("c2"));
        output.DetachConnection("c3", "p1"); // not p1's: ignored
        Assert.NotNull(map.Get("c3"));

        output.DetachPlayer("p1");
        Assert.True(map.IsKicked("c2"));
        Assert.False(map.IsKicked("c3"));
        map.ForgetKicked("c2");
        Assert.False(map.IsKicked("c2"));
        output.Close();
        await output.Completion;
        Assert.Contains("remove c1 room:K7M2QX:players", hub.Calls);
    }

    [Fact]
    public async Task Work_runs_in_emit_order_on_the_right_targets()
    {
        var hub = new RecordingHubContext();
        var map = new ConnectionMap();
        var output = new SignalRRoomOutput(Code, hub, map, NullLogger.Instance);

        output.AttachHost("h1");
        output.AttachPlayer("c1", "p1");
        output.ToHost(HostEvent.Paused(new Paused(true)));
        output.ToAllPlayers(PlayerEvent.ShopClosed());
        output.ToPlayer("p1", PlayerEvent.Kicked());
        output.ToHostConnection("h1", HostEvent.PlayerLeft(new PlayerLeft("p1")));
        output.ToPlayerConnection("c1", PlayerEvent.Paused(new Paused(false)));
        output.Close();
        await output.Completion;

        Assert.Equal(
        [
            "add h1 room:K7M2QX:host",
            "add c1 room:K7M2QX:players",
            "add c1 player:K7M2QX:p1",
            "group room:K7M2QX:host Paused 1",
            "group room:K7M2QX:players ShopClosed 0",
            "group player:K7M2QX:p1 Kicked 0",
            "client h1 PlayerLeft 1",
            "client c1 Paused 1",
            "remove c1 player:K7M2QX:p1",
            "remove c1 room:K7M2QX:players",
            "remove h1 room:K7M2QX:host",
        ], hub.Calls.Where(c => !c.StartsWith("remove", StringComparison.Ordinal)).Concat(
            hub.Calls.Where(c => c.StartsWith("remove", StringComparison.Ordinal)).Order(StringComparer.Ordinal)));
        Assert.Equal(new Paused(true), hub.Payloads[3]);
        Assert.Equal(0, map.Count);
    }

    [Fact]
    public void Attach_updates_the_connection_map_before_returning()
    {
        var map = new ConnectionMap();
        var output = new SignalRRoomOutput(Code, new RecordingHubContext(blockUntilReleased: true), map, NullLogger.Instance);

        output.AttachPlayer("c1", "p1");
        output.AttachHost("h1");

        Assert.Equal(new ConnectionInfo(Code, ConnectionRole.Player, "p1"), map.Get("c1"));
        Assert.Equal(new ConnectionInfo(Code, ConnectionRole.Host, null), map.Get("h1"));
    }

    [Fact]
    public async Task Detach_removes_every_connection_of_the_player_after_queued_events()
    {
        var hub = new RecordingHubContext();
        var map = new ConnectionMap();
        var output = new SignalRRoomOutput(Code, hub, map, NullLogger.Instance);
        output.AttachPlayer("c1", "p1");
        output.AttachPlayer("c2", "p1");
        output.AttachPlayer("c3", "p2");

        output.ToPlayer("p1", PlayerEvent.Kicked());
        output.DetachPlayer("p1");

        Assert.Null(map.Get("c1"));
        Assert.Null(map.Get("c2"));
        Assert.NotNull(map.Get("c3"));
        output.Close();
        await output.Completion;
        var kicked = hub.Calls.IndexOf("group player:K7M2QX:p1 Kicked 0");
        var removed = hub.Calls.IndexOf("remove c1 player:K7M2QX:p1");
        Assert.True(kicked >= 0 && removed > kicked);
        Assert.Contains("remove c2 room:K7M2QX:players", hub.Calls);
    }

    [Fact]
    public async Task A_failed_send_is_logged_and_the_pump_continues()
    {
        var hub = new RecordingHubContext { FailGroup = "room:K7M2QX:host" };
        var output = new SignalRRoomOutput(Code, hub, new ConnectionMap(), NullLogger.Instance);

        output.ToHost(HostEvent.ShopClosed());
        output.ToAllPlayers(PlayerEvent.ShopClosed());
        output.Close();
        await output.Completion;

        Assert.Contains("group room:K7M2QX:players ShopClosed 0", hub.Calls);
    }

    [Fact]
    public async Task Nothing_is_sent_after_close()
    {
        var hub = new RecordingHubContext();
        var output = new SignalRRoomOutput(Code, hub, new ConnectionMap(), NullLogger.Instance);
        output.Close();
        await output.Completion;

        output.ToHost(HostEvent.ShopClosed());

        Assert.Empty(hub.Calls);
    }

    [Fact]
    public void Factory_binds_outputs_to_their_room()
    {
        var factory = new SignalRRoomOutputFactory(new RecordingHubContext(), new ConnectionMap(),
            NullLogger<SignalRRoomOutputFactory>.Instance);

        Assert.IsType<SignalRRoomOutput>(factory.For(Code));
    }
}

/// <summary>Records hub sends and group changes as strings, in call order.</summary>
public sealed class RecordingHubContext(bool blockUntilReleased = false) : IHubContext<GameHub>, IHubClients, IGroupManager
{
    private readonly Lock _gate = new();
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<string> _calls = [];
    private readonly List<object?> _payloads = [];

    public string? FailGroup { get; init; }

    public List<string> Calls
    {
        get
        {
            lock (_gate)
                return [.. _calls];
        }
    }

    public List<object?> Payloads
    {
        get
        {
            lock (_gate)
                return [.. _payloads];
        }
    }

    public IHubClients Clients => this;
    public IGroupManager Groups => this;

    public void Release() => _release.TrySetResult();

    public IClientProxy Client(string connectionId) => new Proxy(this, $"client {connectionId}");
    public IClientProxy Group(string groupName) => new Proxy(this, $"group {groupName}", groupName == FailGroup);
    public IClientProxy All => throw new NotSupportedException();
    public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
    IClientProxy IHubClients<IClientProxy>.Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();
    public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
    IClientProxy IHubClients<IClientProxy>.Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();
    public IClientProxy User(string userId) => throw new NotSupportedException();
    public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();

    public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
        Record($"add {connectionId} {groupName}", null);

    public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
        Record($"remove {connectionId} {groupName}", null);

    private async Task Record(string call, object? payload)
    {
        if (blockUntilReleased)
            await _release.Task;
        lock (_gate)
        {
            _calls.Add(call);
            _payloads.Add(payload);
        }
    }

    private sealed class Proxy(RecordingHubContext owner, string target, bool fail = false) : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) =>
            fail
                ? Task.FromException(new IOException("send failed"))
                : owner.Record($"{target} {method} {args.Length}", args.Length > 0 ? args[0] : null);
    }
}
