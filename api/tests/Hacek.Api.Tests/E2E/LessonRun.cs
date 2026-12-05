using System.Net.Http.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Tests.E2E;

/// <summary>One lesson driven over the real hub: the host client, the bots, and the virtual-time step loop
/// (advance the fake clock → wait for every client to see everything the room emitted → each bot acts).</summary>
public sealed class LessonRun(E2EApp app, RoomCreated room, E2EClient host)
{
    private RoomState? _snapshot;
    private int _sessions;

    public E2EApp App { get; } = app;
    public RoomCreated Room { get; } = room;
    public string Code => Room.Code;
    public E2EClient Host { get; } = host;
    public List<LessonBot> Bots { get; } = [];
    public DateTimeOffset Now => App.Clock.UtcNow;

    public Dictionary<string, LessonBot> AskOwners { get; } = new(StringComparer.Ordinal);
    public List<(LessonBot Bot, string Kind, ProbeAction Action)> ProbeActions { get; } = [];
    public List<string> Problems { get; } = [];
    public int ChestProbesOpened { get; set; }
    public int AsksAnswered { get; set; }
    public int Verifies { get; set; }
    public int Steps { get; private set; }

    public static async Task<LessonRun> CreateAsync(E2EApp app, HttpClient http, int quizMinutes, bool traps = true)
    {
        var response = await http.PostAsJsonAsync("/api/rooms", new CreateRoom(8, quizMinutes, traps, true, true), HacekJson.Options);
        response.EnsureSuccessStatusCode();
        var room = (await response.Content.ReadFromJsonAsync<RoomCreated>(HacekJson.Options))!;
        app.Codes.Add(room.Code);
        var host = await app.ConnectAsync(host: true, "host");
        return new LessonRun(app, room, host);
    }

    public string NewSession() => $"{Guid.NewGuid():D}";

    public IEnumerable<LessonBot> Active => Bots.Where(b => !b.Kicked && !b.Offline);

    /// <summary>Joins a new player bot: Join (+ teacherToken for the teacher).</summary>
    public async Task<(LessonBot Bot, JoinResult Result)> JoinAsync(Style style)
    {
        var index = Bots.Count;
        var client = await App.ConnectAsync(host: false, $"p{index}-{style}");
        var bot = new LessonBot(index, style, NewSession(), client);
        var result = await client.Call<JoinResult>(nameof(IPlayerHub.Join),
            new JoinRequest(Code, bot.SessionId, style == Style.Teacher ? Room.TeacherToken : null));
        bot.PlayerId = result.Player.PlayerId;
        bot.Nick = result.Player.Nick;
        Bots.Add(bot);
        _sessions++;
        return (bot, result);
    }

    /// <summary>Room snapshot (god view for answer keys), cached until the next clock step.</summary>
    public async Task<RoomState?> SnapshotAsync() => _snapshot ??= await App.SnapshotAsync(Code);

    public void InvalidateSnapshot() => _snapshot = null;

    /// <summary>Every active client has seen everything the room emitted so far.</summary>
    public async Task FlushAsync()
    {
        await App.DrainAsync();
        if (App.Registry.TryGet(Code) is null)
            return;
        var token = Guid.NewGuid().ToString("N");
        var bots = Active.ToList();
        App.Outputs.Mark(Code, token, bots.Select(b => b.PlayerId));
        try
        {
            await Host.WaitFlushAsync(token);
            foreach (var bot in bots)
                await bot.Client.WaitFlushAsync(token);
        }
        catch (TimeoutException) when (App.Registry.TryGet(Code) is null)
        {
            // The room closed (EndLesson) between the check above and the marker: its connections left the groups,
            // so the marker can't arrive; there is nothing more to flush.
        }
        InvalidateSnapshot();
    }

    /// <summary>Advance virtual time, flush, let every bot act.</summary>
    public async Task StepAsync(TimeSpan? by = null)
    {
        Steps++;
        await App.AdvanceAsync(by ?? TimeSpan.FromSeconds(1));
        await FlushAsync();
        foreach (var bot in Active.ToList())
            await bot.ActAsync(this);
    }

    public async Task FlushAndConsumeAsync()
    {
        await FlushAsync();
        foreach (var bot in Bots)
            bot.Consume();
    }

    /// <summary>All clients this lesson ever had (reconnects included).</summary>
    public IEnumerable<E2EClient> AllClients => Bots.SelectMany(b => b.Clients).Prepend(Host);
}
