using System.Net;
using System.Text.Json;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Time;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Tests.Infrastructure;

public sealed class HttpPipelineTests(OfflineApiFactory factory) : IClassFixture<OfflineApiFactory>
{
    [Fact]
    public async Task Unknown_route_is_a_problem_with_code_and_no_request_ids()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("notFound", body.RootElement.GetProperty("code").GetString());
        Assert.False(body.RootElement.TryGetProperty("traceId", out _));
        Assert.False(body.RootElement.TryGetProperty("instance", out _));
    }

    [Fact]
    public async Task Cors_allows_configured_origin_without_credentials()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/health");
        request.Headers.Add("Origin", "http://localhost:5173");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await client.SendAsync(request);

        Assert.Equal("http://localhost:5173", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    [Fact]
    public async Task Cors_rejects_unknown_origin()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/health");
        request.Headers.Add("Origin", "https://evil.example");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public void System_clock_is_registered()
    {
        Assert.IsType<SystemClock>(factory.Services.GetRequiredService<IClock>());
    }

    [Fact]
    public void Fake_clock_advances_only_when_told()
    {
        var clock = new FakeClock();
        var start = clock.UtcNow;

        clock.Advance(TimeSpan.FromSeconds(90));

        Assert.Equal(start.AddSeconds(90), clock.UtcNow);
    }

    [Fact]
    public void Kestrel_sends_no_server_header_and_caps_request_bodies()
    {
        var kestrel = factory.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;
        Assert.False(kestrel.AddServerHeader);
        Assert.Equal(HttpSetup.MaxRequestBodyBytes, kestrel.Limits.MaxRequestBodySize);
    }

    [Fact]
    public void Hub_websocket_origins_are_the_cors_origins()
    {
        var ws = factory.Services.GetRequiredService<IOptions<WebSocketOptions>>().Value;
        Assert.Equal(["http://localhost:5173"], ws.AllowedOrigins);
    }

    [Fact]
    public void Startup_fails_outside_development_without_cors_origins()
    {
        using var production = new NoCorsFactory("Production");
        var ex = Assert.ThrowsAny<Exception>(() => production.CreateClient());
        Assert.Contains("Cors:Origins is required", ex.ToString());
    }

    [Fact]
    public async Task Development_starts_without_cors_origins()
    {
        using var development = new NoCorsFactory("Development");
        using var client = development.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
    }

    private sealed class NoCorsFactory(string environment) : OfflineApiFactory
    {
        protected override string Environment => environment;
        protected override IReadOnlyDictionary<string, string?> Overrides { get; } =
            new Dictionary<string, string?> { ["Cors:Origins"] = "" };
    }
}
