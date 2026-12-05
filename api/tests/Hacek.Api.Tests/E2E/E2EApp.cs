using System.Collections.Concurrent;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Infrastructure.Realtime;
using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Infrastructure.Time;
using Hacek.Api.Tests.Content;
using Hacek.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hacek.Api.Tests.E2E;

/// <summary>
/// The real composition root (Program.cs) on TestServer with only time, content, snapshots and the rate limiter
/// swapped for test doubles: a fake clock with deterministic timers (the whole lesson runs in virtual time), the
/// repo content via <see cref="JsonContentCatalog"/>, in-memory snapshots, a fast rate limiter. Postgres and
/// Redis point at closed ports (nothing needs to run). The room output is the production SignalR output wrapped
/// so the test can append a flush marker behind everything a room has emitted.
/// </summary>
public sealed class E2EApp : WebApplicationFactory<Program>
{
    public const string FlushEvent = "E2EFlush";

    private readonly string _policy;
    private readonly int _leanMinLessons;

    public static readonly DateTimeOffset Start = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    /// <param name="policy">Engine:Policy for this app (the full lesson runs under the rule and under active LEAN).</param>
    /// <param name="leanMinLessons">Engine:LeanMinLessons (0 = LEAN decides from the first lesson).</param>
    public E2EApp(string policy = "rule", int leanMinLessons = 20)
    {
        _policy = policy;
        _leanMinLessons = leanMinLessons;
        Clock = new FakeClock(Start);
        Timers = new FakeTimerFactory(Clock);
        Snapshots = new InMemorySnapshotStore(Clock);
    }

    public FakeClock Clock { get; }
    public FakeTimerFactory Timers { get; }
    public InMemorySnapshotStore Snapshots { get; }
    public E2EOutputFactory Outputs => Services.GetRequiredService<E2EOutputFactory>();
    public RoomRegistry Registry => Services.GetRequiredService<RoomRegistry>();

    /// <summary>Codes of the rooms this test created (drained on every clock step).</summary>
    public ConcurrentBag<string> Codes { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config
            .AddInMemoryCollection(OfflineApiFactory.Settings)
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Engine:Policy"] = _policy,
                ["Engine:LeanMinLessons"] = _leanMinLessons.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["Engine:Native"] = "false",
                ["Game:PublicBaseUrl"] = "https://hacek.example",
                ["Game:VideoUrl"] = "/media/test.mp4",
            }));
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IClock>(Clock);
            services.AddSingleton<ITimerFactory>(Timers);
            services.AddSingleton<ISnapshotStore>(Snapshots);
            services.AddSingleton<IContentCatalog>(new JsonContentCatalog(ContentTestData.RepoContentDirectory, clock: Clock));
            services.AddSingleton(new HubRateLimiter(new WarpTime(1000)));
            services.AddSingleton(new ReactRateLimiter(new WarpTime(1000)));
            services.AddSingleton(sp => new E2EOutputFactory(new SignalRRoomOutputFactory(
                sp.GetRequiredService<IHubContext<GameHub>>(),
                sp.GetRequiredService<ConnectionMap>(),
                sp.GetRequiredService<ILogger<SignalRRoomOutputFactory>>())));
            services.AddSingleton<IRoomOutputFactory>(sp => sp.GetRequiredService<E2EOutputFactory>());
        });
    }

    /// <summary>Waits until every live room processed everything posted so far.</summary>
    public async Task DrainAsync()
    {
        foreach (var code in Codes.Distinct())
        {
            if (Registry.TryGet(code) is { } room)
            {
                try
                {
                    await room.DrainAsync().WaitAsync(TimeSpan.FromSeconds(10));
                }
                catch (GameException)
                {
                    // Closed meanwhile.
                }
            }
        }
    }

    /// <summary>Moves virtual time forward, firing room timers in due order (each followed by a drain).</summary>
    public async Task AdvanceAsync(TimeSpan by)
    {
        await DrainAsync();
        await Timers.AdvanceAsync(by, DrainAsync);
    }

    public async Task<RoomState?> SnapshotAsync(string code)
    {
        await DrainAsync();
        var json = await Snapshots.LoadAsync(code, CancellationToken.None);
        return json is null ? null : RoomStateJson.Deserialize(json);
    }

    /// <summary>A started SignalR client on /hub/game over TestServer WebSockets (skipNegotiation, HacekJson).</summary>
    public async Task<E2EClient> ConnectAsync(bool host, string label)
    {
        var server = Server;
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, RealtimeSetup.GameHubPath.TrimStart('/')), o =>
            {
                o.Transports = HttpTransportType.WebSockets;
                o.SkipNegotiation = true;
                o.WebSocketFactory = async (context, ct) => await server.CreateWebSocketClient().ConnectAsync(context.Uri, ct);
            })
            .AddJsonProtocol(o => HacekJson.Apply(o.PayloadSerializerOptions))
            .Build();
        var client = new E2EClient(connection, host, label, () => Clock.UtcNow);
        await connection.StartAsync();
        return client;
    }
}

/// <summary>Production SignalR output per room, remembered so the test can enqueue flush markers.</summary>
public sealed class E2EOutputFactory(SignalRRoomOutputFactory inner) : IRoomOutputFactory
{
    private readonly ConcurrentDictionary<string, IRoomOutput> _outputs = new(StringComparer.Ordinal);

    public IRoomOutput For(string code)
    {
        var output = inner.For(code);
        _outputs[code] = output;
        return output;
    }

    /// <summary>Enqueues the marker behind everything the room emitted so far: to the host group and to each listed
    /// player's group. Per connection SignalR keeps order, so a client that saw the marker saw everything before it.</summary>
    public void Mark(string code, string token, IEnumerable<string> playerIds)
    {
        var output = _outputs[code];
        output.ToHost(new HostEvent(E2EApp.FlushEvent, token));
        foreach (var id in playerIds)
            output.ToPlayer(id, new PlayerEvent(E2EApp.FlushEvent, token));
    }
}

/// <summary>Monotonic time running <paramref name="factor"/>× faster than real time (rate limiter refill).</summary>
internal sealed class WarpTime(long factor) : TimeProvider
{
    public override long TimestampFrequency => global::System.Diagnostics.Stopwatch.Frequency;
    public override long GetTimestamp() => global::System.Diagnostics.Stopwatch.GetTimestamp() * factor;
}
