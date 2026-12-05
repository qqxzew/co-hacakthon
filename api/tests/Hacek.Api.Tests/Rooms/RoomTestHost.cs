using System.Collections.Concurrent;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Infrastructure.Realtime;
using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Infrastructure.Time;
using Hacek.Api.Tests.Game;
using Hacek.Engine;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hacek.Api.Tests.Rooms;

/// <summary>
/// The rooms slice in a real ASP.NET pipeline on TestServer: HTTP setup (Problem shaping, validation), the two
/// room endpoints, /hub/game over TestServer WebSockets, and the room services wired as in production except the
/// test doubles (in-memory snapshots, fixed content, TestEngine). Independent of Program.cs, so it needs no
/// Postgres/Redis and no other slice's DI. System clock + system timers: rooms run live.
/// </summary>
public sealed class RoomTestHost : IAsyncDisposable
{
    /// <summary>Skip reason for tests that drive the real Room command handlers (integrator slice, still stubs
    /// while the slices are built in parallel). Set to null once Room.Handle* (Join, HostJoin, Resync, Kick,
    /// EndLesson, GetRoomInfo, …) are implemented: those tests then run.</summary>
    public const string? NeedsRoomHandlers = null;

    private RoomTestHost(WebApplication app)
    {
        App = app;
        Server = app.GetTestServer();
    }

    public WebApplication App { get; }
    public TestServer Server { get; }
    public RoomRegistry Registry => App.Services.GetRequiredService<RoomRegistry>();
    public ConnectionMap Connections => App.Services.GetRequiredService<ConnectionMap>();
    public InMemorySnapshotStore Snapshots => App.Services.GetRequiredService<InMemorySnapshotStore>();

    /// <param name="fastRateLimit">The hub rate limiter refills 100× faster (flow tests make many calls per connection).</param>
    public static async Task<RoomTestHost> StartAsync(Action<GameOptions>? configure = null, bool fastRateLimit = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:Origins"] = "http://localhost:5173" });

        var services = builder.Services;
        services.AddOptions<CorsSettings>().BindConfiguration(CorsSettings.Section);
        services.AddHacekHttp().AddHacekRealtime().AddHacekHubErrors();
        services.Configure<GameOptions>(o =>
        {
            o.PublicBaseUrl = "https://hacek.example";
            o.VideoUrl = "/media/test.mp4";   // production default is null (no video shipped)
            configure?.Invoke(o);
        });
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IContentCatalog>(new FixedContentCatalog());
        services.AddSingleton<InMemorySnapshotStore>();
        services.AddSingleton<ISnapshotStore>(sp => sp.GetRequiredService<InMemorySnapshotStore>());
        services.AddSingleton<IRoomLease, SingleReplicaLease>();
        services.AddSingleton<ICommandBus, LocalCommandBus>();
        services.AddSingleton<LiveConnections>();
        services.AddSingleton<ITimerFactory, SystemTimerFactory>();
        services.AddSingleton<IEngine>(new TestEngine());
        services.AddSingleton<ConnectionMap>();
        services.AddSingleton(new HubRateLimiter(fastRateLimit ? new FastTime() : null));
        services.AddSingleton(new ReactRateLimiter(fastRateLimit ? new FastTime() : null));
        services.AddSingleton<RoomCreateLimiter>();
        services.AddSingleton<IRoomOutputFactory, SignalRRoomOutputFactory>();
        services.AddSingleton<IRoomFactory, RoomFactory>();
        services.AddSingleton<RoomRegistry>();
        services.AddSingleton<IRoomLifetime>(sp => sp.GetRequiredService<RoomRegistry>());

        var app = builder.Build();
        app.UseHacekHttp();
        CreateRoomEndpoint.MapEndpoint(app);
        GetRoomEndpoint.MapEndpoint(app);
        app.MapGameHub<GameHub>();
        await app.StartAsync();
        return new RoomTestHost(app);
    }

    public HttpClient CreateClient() => Server.CreateClient();

    /// <summary>A started SignalR client on /hub/game (WebSockets only, skipNegotiation, HacekJson) that records
    /// every event of the given role's event set in arrival order.</summary>
    public async Task<HubClient> ConnectAsync(ConnectionRole role)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, RealtimeSetup.GameHubPath.TrimStart('/')), o =>
            {
                o.Transports = HttpTransportType.WebSockets;
                o.SkipNegotiation = true;
                o.WebSocketFactory = async (context, ct) => await Server.CreateWebSocketClient().ConnectAsync(context.Uri, ct);
            })
            .AddJsonProtocol(o => HacekJson.Apply(o.PayloadSerializerOptions))
            .Build();
        var client = new HubClient(connection);
        var events = role == ConnectionRole.Host ? typeof(IHostClient) : typeof(IPlayerClient);
        foreach (var method in events.GetMethods())
        {
            var name = method.Name;
            connection.On(name, [.. method.GetParameters().Select(p => p.ParameterType)], args =>
            {
                client.Record(name, args.Length > 0 ? args[0] : null);
                return Task.CompletedTask;
            });
        }
        await connection.StartAsync();
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        await App.StopAsync();
        await App.DisposeAsync();
    }
}

/// <summary>Monotonic time running 100× faster than real time.</summary>
internal sealed class FastTime : TimeProvider
{
    public override long TimestampFrequency => global::System.Diagnostics.Stopwatch.Frequency;
    public override long GetTimestamp() => global::System.Diagnostics.Stopwatch.GetTimestamp() * 100;
}

/// <summary>A SignalR client plus the events it received.</summary>
public sealed class HubClient(HubConnection connection) : IAsyncDisposable
{
    private readonly ConcurrentQueue<(string Name, object? Payload)> _events = new();

    public HubConnection Connection { get; } = connection;

    public IReadOnlyList<(string Name, object? Payload)> Events => [.. _events];

    public IReadOnlyList<string> EventNames => [.. _events.Select(e => e.Name)];

    internal void Record(string name, object? payload) => _events.Enqueue((name, payload));

    /// <summary>Waits until an event with this name has arrived.</summary>
    public async Task<T> WaitForAsync<T>(string name, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (DateTime.UtcNow < deadline)
        {
            foreach (var (n, payload) in _events)
            {
                if (n == name)
                    return (T)payload!;
            }
            await Task.Delay(10);
        }
        throw new TimeoutException($"No {name} event.");
    }

    public async Task WaitForAsync(string name, TimeSpan? timeout = null) => await WaitForAsync<object?>(name, timeout);

    /// <summary>Waits until <paramref name="n"/> events with this name have arrived; returns the n-th.</summary>
    public async Task<T> WaitForNthAsync<T>(string name, int n, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (DateTime.UtcNow < deadline)
        {
            var matching = _events.Where(e => e.Name == name).ToList();
            if (matching.Count >= n)
                return (T)matching[n - 1].Payload!;
            await Task.Delay(10);
        }
        throw new TimeoutException($"Fewer than {n} {name} events.");
    }

    public async ValueTask DisposeAsync() => await Connection.DisposeAsync();
}
