using Hacek.Api.Infrastructure.Config;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Llm;

public static class LlmSetup
{
    /// <summary>Registers <see cref="ILlmClient"/> (typed HttpClient, no body logging) and its outage
    /// circuit. Idempotent. <see cref="LlmOptions"/> is bound by AddHacekOptions; bound here too so the
    /// slice also works on its own (tests).</summary>
    public static IServiceCollection AddHacekLlm(this IServiceCollection services, IConfiguration configuration)
    {
        if (services.Any(d => d.ServiceType == typeof(LlmCircuit)))
            return services;

        services.AddOptions<LlmOptions>().Bind(configuration.GetSection(LlmOptions.Section));
        services.AddOptions<LlmRuntimeOptions>().Bind(configuration.GetSection(LlmOptions.Section));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<LlmCircuit>();

        services.AddHttpClient<ILlmClient, OpenAiCompatibleClient>((sp, http) =>
            {
                var baseUrl = sp.GetRequiredService<IOptions<LlmOptions>>().Value.BaseUrl;
                if (Uri.TryCreate(baseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var uri))
                    http.BaseAddress = uri;
                http.Timeout = Timeout.InfiniteTimeSpan; // per-call timeouts in the client (streaming needs longer)
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                ConnectTimeout = TimeSpan.FromSeconds(5),
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            })
            // The default HttpClient loggers write request URIs and timings; drop them entirely.
            .RemoveAllLoggers();
        return services;
    }
}
