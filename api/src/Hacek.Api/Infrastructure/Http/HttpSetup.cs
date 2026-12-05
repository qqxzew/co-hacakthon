using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Json;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;
using KestrelServerOptions = Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions;

namespace Hacek.Api.Infrastructure.Http;

public static class HttpSetup
{
    /// <summary>Default request body limit. REST bodies are a few hundred bytes; the AI check upload
    /// raises its own limit per endpoint (<c>[RequestSizeLimit]</c>, 5 MB). WebSocket upgrades are exempt;
    /// hub messages have their own cap (RealtimeSetup).</summary>
    public const long MaxRequestBodyBytes = 64 * 1024;

    /// <summary>Global cap of open WebSockets per replica (MaxRooms 200 × a full class fits several times over).</summary>
    public const long MaxUpgradedConnections = 20_000;

    public static IServiceCollection AddHacekHttp(this IServiceCollection services)
    {
        services.Configure<KestrelServerOptions>(o =>
        {
            o.AddServerHeader = false;   // no "Server: Kestrel"
            o.Limits.MaxRequestBodySize = MaxRequestBodyBytes;
            o.Limits.MaxConcurrentUpgradedConnections = MaxUpgradedConnections;
        });
        services.ConfigureHttpJsonOptions(o => HacekJson.Apply(o.SerializerOptions));
        services.AddProblemDetails(o => o.CustomizeProblemDetails = Problems.Shape);
        services.AddValidation(); // DataAnnotations on endpoint parameters → 400 validation Problem

        // CORS from Cors:Origins. No AllowCredentials: the API uses no cookies.
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<CorsSettings>, IHostEnvironment>((cors, settings, env) =>
            cors.AddDefaultPolicy(policy => policy
                .SetIsOriginAllowed(origin => settings.Value.IsAllowed(origin, env.IsDevelopment()))
                .AllowAnyHeader()
                .AllowAnyMethod()));
        return services;
    }

    public static WebApplication UseHacekHttp(this WebApplication app)
    {
        // Every error is a Problem: unhandled exceptions (500, malformed requests keep their 4xx)
        // and bodiless 4xx/5xx such as unknown routes. Exception details never reach the client.
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            StatusCodeSelector = ex => ex is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
        });
        app.UseStatusCodePages();
        app.UseCors();
        if (app.Environment.IsDevelopment())
        {
            // Development: the WebSocket middleware allows any Origin (RealtimeSetup), so check it here:
            // listed origins or loopback on any port only.
            var cors = app.Services.GetRequiredService<IOptions<CorsSettings>>();
            app.Use((context, next) =>
            {
                // The WebSocket feature only exists inside the hub's own pipeline, so match the path, not IsWebSocketRequest.
                if (context.Request.Path.StartsWithSegments(Realtime.RealtimeSetup.GameHubPath)
                    && context.Request.Headers.Origin is { Count: > 0 } origin
                    && !cors.Value.IsAllowed(origin.ToString(), development: true))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                }
                return next(context);
            });
        }
        return app;
    }
}
