using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Reports;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Infrastructure.Realtime;
using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Infrastructure.Time;
using Hacek.Api.Tests.Game;
using Hacek.Api.Tests.Rooms;
using Hacek.Engine;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Hacek.Api.Tests.Replicas;

/// <summary>The local Redis (compose, 127.0.0.1:6379). Tests that need it return early when it is not reachable,
/// so the default suite stays green without it.</summary>
internal static class LocalRedis
{
    // Database 13: keys stay apart from a dev API on the same Redis (pub/sub is global, but a dev replica
    // that hears a test handoff finds no snapshot in its own database and leaves the room alone).
    public const string Connection = "127.0.0.1:6379,defaultDatabase=13";

    public static async Task<IConnectionMultiplexer?> TryConnectAsync()
    {
        var options = ConfigurationOptions.Parse($"{Connection},connectTimeout=500,connectRetry=0");
        options.AbortOnConnectFail = false;
        var redis = await ConnectionMultiplexer.ConnectAsync(options);
        if (redis.IsConnected)
            return redis;
        await redis.DisposeAsync();
        return null;
    }

    /// <summary>A valid-looking room code that no real room uses (test keys are deleted afterwards).</summary>
    public static string NewCode() => RoomTokens.NewCode();
}

/// <summary>
/// One api replica on TestServer, wired like production for rooms: real Redis lease, command bus, fenced Redis
/// snapshots (+ memory fallback), SignalR Redis backplane, graceful shutdown; test doubles for content and the
/// engine. Two of these with different replica ids and their own Redis connections behave like two pods.
/// </summary>
public sealed class ReplicaTestHost : IAsyncDisposable
{
    private bool _stopped;

    private ReplicaTestHost(WebApplication app, IConnectionMultiplexer redis)
    {
        App = app;
        Redis = redis;
        Server = app.GetTestServer();
    }

    public WebApplication App { get; }
    public TestServer Server { get; }
    public IConnectionMultiplexer Redis { get; }
    public RoomRegistry Registry => App.Services.GetRequiredService<RoomRegistry>();
    public RedisRoomLease Lease => App.Services.GetRequiredService<RedisRoomLease>();
    public RedisCommandBus Bus => App.Services.GetRequiredService<RedisCommandBus>();
    public RemoteRoomCalls Remote => App.Services.GetRequiredService<RemoteRoomCalls>();
    public LiveConnections Live => App.Services.GetRequiredService<LiveConnections>();
    public string ReplicaId => App.Services.GetRequiredService<ReplicaIdentity>().Id;

    /// <summary>Null when the local Redis is not reachable.</summary>
    public static async Task<ReplicaTestHost?> TryStartAsync(string replicaId)
    {
        var redis = await LocalRedis.TryConnectAsync();
        if (redis is null)
            return null;

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cors:Origins"] = "http://localhost:5173",
            ["Redis:Connection"] = LocalRedis.Connection,
            ["Redis:Backplane"] = "true",
        });

        var services = builder.Services;
        services.AddOptions<CorsSettings>().BindConfiguration(CorsSettings.Section);
        services.AddOptions<RedisOptions>().BindConfiguration(RedisOptions.Section);
        services.AddHacekHttp().AddHacekRealtime().AddHacekHubErrors();
        services.Configure<GameOptions>(o =>
        {
            o.PublicBaseUrl = "https://hacek.example";
            o.VideoUrl = "/media/test.mp4";
        });
        services.AddSingleton(redis);
        services.AddSingleton(new ReplicaIdentity(replicaId));
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IContentCatalog>(new FixedContentCatalog());
        services.AddSingleton<InMemorySnapshotStore>();
        services.AddSingleton<ISnapshotStore, ResilientSnapshotStore>();
        services.AddHacekReplicas();
        services.AddHacekBackplane<GameHub>();
        services.AddSingleton<ITimerFactory, SystemTimerFactory>();
        services.AddSingleton<IEngine>(new TestEngine());
        services.AddSingleton<ConnectionMap>();
        services.AddSingleton(new HubRateLimiter(new FastTime()));
        services.AddSingleton(new ReactRateLimiter(new FastTime()));
        services.AddSingleton<RoomCreateLimiter>();
        services.AddSingleton<IRoomOutputFactory, SignalRRoomOutputFactory>();
        services.AddSingleton<IRoomFactory, RoomFactory>();
        services.AddSingleton<RoomRegistry>();
        services.AddSingleton<IRoomLifetime>(sp => sp.GetRequiredService<RoomRegistry>());

        var app = builder.Build();
        app.UseHacekHttp();
        CreateRoomEndpoint.MapEndpoint(app);
        GetRoomEndpoint.MapEndpoint(app);
        GetReport.MapEndpoint(app);
        app.MapGameHub<GameHub>();
        await app.StartAsync();
        var host = new ReplicaTestHost(app, redis);
        await host.WaitForBusAsync();
        return host;
    }

    public HttpClient CreateClient() => Server.CreateClient();

    /// <summary>A started client on /hub/game recording the role's events (as RoomTestHost.ConnectAsync).</summary>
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

    /// <summary>SIGTERM equivalent: the host stops (graceful shutdown runs in StoppingAsync).</summary>
    public async Task StopAsync()
    {
        if (_stopped)
            return;
        _stopped = true;
        await App.StopAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        await App.DisposeAsync();
        await Redis.DisposeAsync();
    }

    private async Task WaitForBusAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!Bus.IsActive && DateTime.UtcNow < deadline)
            await Task.Delay(20);
        if (!Bus.IsActive)
            throw new InvalidOperationException("Command bus did not subscribe.");
    }
}
