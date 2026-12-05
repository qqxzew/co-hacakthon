using System.Net;

namespace Hacek.Api.Tests.Infrastructure;

public sealed class DevelopmentApiFactory : OfflineApiFactory
{
    protected override string Environment => "Development";
}

public class DevOriginHubTests(DevelopmentApiFactory factory) : IClassFixture<DevelopmentApiFactory>
{
    private async Task<HttpStatusCode> HubWithOrigin(string origin)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/hub/game/negotiate?negotiateVersion=1");
        request.Headers.Add("Origin", origin);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    [Fact]
    public async Task Development_hub_rejects_foreign_origins() =>
        Assert.Equal(HttpStatusCode.Forbidden, await HubWithOrigin("http://evil.example"));

    [Theory]
    [InlineData("http://localhost:5199")]
    [InlineData("http://127.0.0.1:5301")]
    [InlineData("http://localhost:5173")]
    public async Task Development_hub_accepts_loopback_on_any_port(string origin) =>
        Assert.NotEqual(HttpStatusCode.Forbidden, await HubWithOrigin(origin));
}
