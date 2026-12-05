using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Hacek.Api.Tests.Infrastructure;

/// <summary>
/// The API with every dependency pointed at a closed local port, so tests need no running
/// Postgres or Redis. Startup must not block on them; readiness must report them as down.
/// </summary>
public class OfflineApiFactory : WebApplicationFactory<Program>
{
    public static readonly Dictionary<string, string?> Settings = new()
    {
        ["ConnectionStrings:Content"] = "Host=127.0.0.1;Port=1;Database=hacek;Username=hacek;Password=test;Timeout=1",
        ["Redis:Connection"] = "127.0.0.1:1,connectTimeout=500,connectRetry=0",
        ["Database:Migrate"] = "false",
        ["Cors:Origins"] = "http://localhost:5173",
        ["Llm:ApiKey"] = "",
        ["Admin:Token"] = "test-admin-token",
    };

    /// <summary>Host environment; "Testing" is neither Development nor Production.</summary>
    protected virtual string Environment => "Testing";

    /// <summary>Per-factory changes on top of <see cref="Settings"/>.</summary>
    protected virtual IReadOnlyDictionary<string, string?> Overrides { get; } = new Dictionary<string, string?>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environment);
        // Added last, so it wins over appsettings and any env vars on the developer's machine.
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(Settings).AddInMemoryCollection(Overrides));
    }
}
