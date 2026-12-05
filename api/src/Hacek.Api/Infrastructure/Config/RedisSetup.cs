using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Hacek.Api.Infrastructure.Config;

public static class RedisSetup
{
    /// <summary>Registers one shared multiplexer, created on first use (not at startup) with
    /// abortConnect=false: the app and its liveness endpoint run with Redis down, and the
    /// multiplexer keeps reconnecting in the background.</summary>
    public static IServiceCollection AddHacekRedis(this IServiceCollection services) =>
        services.AddSingleton<IConnectionMultiplexer>(sp =>
        {
            var options = ConfigurationOptions.Parse(sp.GetRequiredService<IOptions<RedisOptions>>().Value.Connection);
            options.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(options);
        });
}
