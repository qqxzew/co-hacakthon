using System.Net;
using System.Text.Json;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Health;
using Hacek.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Tests.Health;

public sealed class HealthTests(OfflineApiFactory factory) : IClassFixture<OfflineApiFactory>
{
    [Fact]
    public async Task Liveness_is_200_without_postgres_or_redis()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Readiness_is_503_problem_when_dependencies_are_unreachable()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(503, body.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("unavailable", body.RootElement.GetProperty("code").GetString());
        // Public endpoint: the backing services are not named (they are logged instead).
        var text = body.RootElement.GetRawText();
        Assert.DoesNotContain("postgres", text);
        Assert.DoesNotContain("redis", text);
        Assert.False(body.RootElement.TryGetProperty("traceId", out _));
        Assert.False(body.RootElement.TryGetProperty("instance", out _));
    }

    [Fact]
    public async Task Readiness_has_a_migrations_check_that_passes_when_migrate_is_off()
    {
        var checks = factory.Services.GetServices<IReadinessCheck>().ToList();
        var migrations = Assert.Single(checks, c => c.Name == "migrations");
        Assert.True(await migrations.IsReachableAsync(CancellationToken.None));
        Assert.Equal(["migrations", "postgres", "redis"], checks.Select(c => c.Name).Order());
    }

    [Fact]
    public void Migration_state_is_not_ready_until_migrations_are_applied()
    {
        var state = new MigrationState(Options.Create(new DatabaseOptions { Migrate = true }));
        Assert.False(state.Ready);
        state.MarkApplied();
        Assert.True(state.Ready);

        Assert.True(new MigrationState(Options.Create(new DatabaseOptions { Migrate = false })).Ready);
    }
}
