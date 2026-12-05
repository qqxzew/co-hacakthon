using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.StackExchangeRedis;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using RedisHubOptions = Microsoft.AspNetCore.SignalR.StackExchangeRedis.RedisOptions;

namespace Hacek.Api.Infrastructure.Realtime;

/// <summary>
/// SignalR: JSON protocol with the shared contract options, WebSockets only (no sticky sessions,
/// no cookies). The hub itself is mapped with <c>app.MapGameHub&lt;GameHub&gt;()</c>; the Redis backplane is
/// switched on by Redis:Backplane (<see cref="AddHacekBackplane{THub}"/>, ARCHITECTURE.md "Multi-replica").
/// </summary>
public static class RealtimeSetup
{
    public const string GameHubPath = "/hub/game";

    public static IServiceCollection AddHacekRealtime(this IServiceCollection services)
    {
        services.AddSignalR(o =>
            {
                o.EnableDetailedErrors = false;          // never leak exception text to clients
                o.MaximumReceiveMessageSize = 32 * 1024; // hub calls carry ids only
            })
            .AddJsonProtocol(o => HacekJson.Apply(o.PayloadSerializerOptions));

        // Browsers don't apply CORS to WebSockets: restrict the Origin header to the same list.
        // Development leaves the list empty (any origin passes here) and UseHacekHttp admits only listed
        // or loopback origins, because AllowedOrigins can't express "localhost on any port".
        services.AddOptions<Microsoft.AspNetCore.Builder.WebSocketOptions>().Configure<IOptions<CorsSettings>, IHostEnvironment>((ws, cors, env) =>
        {
            if (env.IsDevelopment())
                return;
            foreach (var origin in cors.Value.OriginList)
                ws.AllowedOrigins.Add(origin);
        });
        return services;
    }

    /// <summary>
    /// The hub's lifetime manager: the SignalR Redis backplane when Redis:Backplane is true (several replicas: group
    /// sends, per-connection sends and group membership work across replicas), else the in-process default. Decided
    /// when the hub is first used. The backplane has its own Redis connection (channel prefix "hacek-signalr").
    /// </summary>
    public static IServiceCollection AddHacekBackplane<THub>(this IServiceCollection services) where THub : Hub
    {
        services.AddOptions<RedisHubOptions>()
            .Configure<IOptions<Hacek.Api.Infrastructure.Config.RedisOptions>>((o, redis) =>
            {
                var configuration = ConfigurationOptions.Parse(redis.Value.Connection);
                configuration.AbortOnConnectFail = false;
                configuration.ChannelPrefix = RedisChannel.Literal("hacek-signalr");
                o.Configuration = configuration;
            });
        services.AddSingleton<HubLifetimeManager<THub>>(sp =>
            sp.GetRequiredService<IOptions<Hacek.Api.Infrastructure.Config.RedisOptions>>().Value.Backplane
                ? ActivatorUtilities.CreateInstance<RedisHubLifetimeManager<THub>>(sp)
                : ActivatorUtilities.CreateInstance<DefaultHubLifetimeManager<THub>>(sp));
        return services;
    }

    public static HubEndpointConventionBuilder MapGameHub<THub>(this IEndpointRouteBuilder app) where THub : Hub =>
        app.MapHub<THub>(GameHubPath, o => o.Transports = HttpTransportType.WebSockets);
}
