using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Realtime;

/// <summary>
/// SignalR: JSON protocol with the shared contract options, WebSockets only (no sticky sessions,
/// no cookies). The hub itself is mapped in build step 3 (Rooms) with
/// <c>app.MapGameHub&lt;GameHub&gt;()</c>; the Redis backplane is added in step 11.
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
        services.AddOptions<Microsoft.AspNetCore.Builder.WebSocketOptions>().Configure<IOptions<CorsSettings>>((ws, cors) =>
        {
            foreach (var origin in cors.Value.OriginList)
                ws.AllowedOrigins.Add(origin);
        });
        return services;
    }

    public static HubEndpointConventionBuilder MapGameHub<THub>(this IEndpointRouteBuilder app) where THub : Hub =>
        app.MapHub<THub>(GameHubPath, o => o.Transports = HttpTransportType.WebSockets);
}
