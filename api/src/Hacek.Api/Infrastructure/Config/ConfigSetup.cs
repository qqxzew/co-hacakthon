namespace Hacek.Api.Infrastructure.Config;

public static class ConfigSetup
{
    /// <summary>Binds all options. Validates on start only what the skeleton needs (connection strings, CORS);
    /// later features validate their own sections. Validation messages never include values.</summary>
    public static IServiceCollection AddHacekOptions(this IServiceCollection services)
    {
        services.AddOptions<LlmOptions>().BindConfiguration(LlmOptions.Section);
        services.AddOptions<EngineOptions>().BindConfiguration(EngineOptions.Section);
        services.AddOptions<AdminOptions>().BindConfiguration(AdminOptions.Section);
        // Browsers don't apply CORS to WebSockets, and an empty list means "any Origin" for the hub
        // upgrade (RealtimeSetup). Outside Development the public site origin must be listed, also when
        // web and api share one origin behind the ingress.
        services.AddOptions<CorsSettings>()
            .BindConfiguration(CorsSettings.Section)
            .Validate<IHostEnvironment>((o, env) => env.IsDevelopment() || o.OriginList.Length > 0,
                "Cors:Origins is required outside Development (list the public site origin, also for same-origin ingress).")
            .ValidateOnStart();

        services.AddOptions<RedisOptions>()
            .BindConfiguration(RedisOptions.Section)
            .Validate(o => !string.IsNullOrWhiteSpace(o.Connection), "Redis:Connection is required.")
            .ValidateOnStart();

        services.AddOptions<DatabaseOptions>()
            .BindConfiguration(DatabaseOptions.Section)
            .Configure<IConfiguration>((o, config) => o.ConnectionString = config.GetConnectionString("Content") ?? "")
            .Validate(o => !string.IsNullOrWhiteSpace(o.ConnectionString), "ConnectionStrings:Content is required.")
            .ValidateOnStart();

        return services;
    }
}
