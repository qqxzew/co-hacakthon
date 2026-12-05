using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hacek.Api.Features.Admin;
using Hacek.Api.Features.Articles;
using Hacek.Api.Features.Stats;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Tests.Admin;

public sealed class AdminEndpointTests : IClassFixture<AdminApiFactory>
{
    private readonly AdminApiFactory _factory;

    public AdminEndpointTests(AdminApiFactory factory) => _factory = factory;

    private static StringContent Json<T>(T value) =>
        new(JsonSerializer.Serialize(value, HacekJson.Options), Encoding.UTF8, "application/json");

    private static StringContent Json(JsonNode node) => new(node.ToJsonString(), Encoding.UTF8, "application/json");

    private static async Task<T> Body<T>(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<T>(await response.Content.ReadAsStringAsync(), HacekJson.Options)!;

    private static async Task<JsonObject> ProblemOf(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"{response.StatusCode}: {text}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var node = JsonNode.Parse(text)!.AsObject();
        Assert.Equal(code, (string?)node["code"]);
        Assert.Null(node["traceId"]);
        return node;
    }

    private static ScenarioInput NewScenario(string id)
    {
        var input = AdminTestData.ScenarioInput();
        return input with { Id = id, Scenario = input.Scenario with { ScenarioId = id } };
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong")]
    public async Task Missing_or_wrong_token_is_401(string? token)
    {
        var client = _factory.CreateAdminClient(token);
        await ProblemOf(await client.GetAsync("/api/admin/scenarios"), HttpStatusCode.Unauthorized, ProblemCodes.BadToken);
        await ProblemOf(await client.GetAsync("/api/admin/nonexistent"), HttpStatusCode.Unauthorized, ProblemCodes.BadToken);
        // Rejected before body binding: a malformed body still gets 401, not 400.
        await ProblemOf(await client.PostAsync("/api/admin/stats", new StringContent("{oops", Encoding.UTF8, "application/json")),
            HttpStatusCode.Unauthorized, ProblemCodes.BadToken);
    }

    [Fact]
    public async Task Scenario_lifecycle()
    {
        var client = _factory.CreateAdminClient();
        var id = "sc-test-life-01";
        var before = _factory.Changed.Count;

        var created = await client.PostAsync("/api/admin/scenarios", Json(NewScenario(id)));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal($"/api/admin/scenarios/{id}", created.Headers.Location?.OriginalString);
        var record = await Body<ScenarioRecord>(created);
        Assert.False(record.Approved);
        Assert.Equal(id, record.Scenario.ScenarioId);

        var dup = await ProblemOf(await client.PostAsync("/api/admin/scenarios", Json(NewScenario(id))), HttpStatusCode.Conflict, ProblemCodes.Duplicate);
        Assert.NotNull(dup["errors"]?["id"]);

        var approved = await client.PostAsync($"/api/admin/scenarios/{id}/approve", Json(new Approval(true)));
        var approvedRecord = await Body<ScenarioRecord>(approved);
        Assert.True(approvedRecord.Approved);
        Assert.Equal(record.UpdatedAt, approvedRecord.UpdatedAt); // approve is not an edit

        var list = await Body<List<ScenarioRecord>>(await client.GetAsync("/api/admin/scenarios?approved=true&world=gaming"));
        Assert.Contains(list, s => s.Id == id);
        list = await Body<List<ScenarioRecord>>(await client.GetAsync("/api/admin/scenarios?world=sms"));
        Assert.DoesNotContain(list, s => s.Id == id);
        await ProblemOf(await client.GetAsync("/api/admin/scenarios?world=Gaming"), HttpStatusCode.BadRequest, ProblemCodes.Invalid);

        // Any edit resets approval.
        var edited = NewScenario(id) with { Level = 3 };
        var updated = await client.PutAsync($"/api/admin/scenarios/{id}", Json(edited));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var updatedRecord = await Body<ScenarioRecord>(updated);
        Assert.False(updatedRecord.Approved);
        Assert.Equal(3, updatedRecord.Level);

        var fetched = await Body<ScenarioRecord>(await client.GetAsync($"/api/admin/scenarios/{id}"));
        Assert.Equal(3, fetched.Level);
        Assert.False(fetched.Approved);

        Assert.True(_factory.Changed.Count >= before + 3);
    }

    [Fact]
    public async Task Scenario_errors()
    {
        var client = _factory.CreateAdminClient();

        await ProblemOf(await client.GetAsync("/api/admin/scenarios/missing"), HttpStatusCode.NotFound, ProblemCodes.NotFound);
        await ProblemOf(await client.PutAsync("/api/admin/scenarios/missing-01", Json(NewScenario("missing-01"))), HttpStatusCode.NotFound, ProblemCodes.NotFound);
        await ProblemOf(await client.PostAsync("/api/admin/scenarios/missing/approve", Json(new Approval(true))), HttpStatusCode.NotFound, ProblemCodes.NotFound);

        var mismatch = await ProblemOf(await client.PutAsync("/api/admin/scenarios/other-id", Json(NewScenario("sc-x"))), HttpStatusCode.BadRequest, ProblemCodes.Invalid);
        Assert.NotNull(mismatch["errors"]?["id"]);

        var withSteam = NewScenario("sc-test-steam");
        withSteam = withSteam with { Scenario = withSteam.Scenario with { Sender = new ScenarioSender("Steam Support") } };
        var real = await ProblemOf(await client.PostAsync("/api/admin/scenarios", Json(withSteam)), HttpStatusCode.BadRequest, ProblemCodes.RealBrand);
        Assert.NotNull(real["errors"]?["scenario.sender.name"]);

        await ProblemOf(await client.PostAsync("/api/admin/scenarios", Json(NewScenario("sc-test-zone") with { FlagZoneIds = ["z404"] })),
            HttpStatusCode.BadRequest, ProblemCodes.UnknownZone);

        // Strict JSON: unknown keys are rejected.
        var node = JsonNode.Parse(JsonSerializer.Serialize(NewScenario("sc-test-extra"), HacekJson.Options))!.AsObject();
        node["approved"] = true;
        var extra = await client.PostAsync("/api/admin/scenarios", Json(node));
        Assert.Equal(HttpStatusCode.BadRequest, extra.StatusCode);
    }

    [Fact]
    public async Task Article_lifecycle()
    {
        var client = _factory.CreateAdminClient();
        var input = AdminTestData.ArticleInput() with { Slug = "test-clanek" };

        var created = await client.PostAsync("/api/admin/articles", Json(input));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.False((await Body<ArticleRecord>(created)).Approved);
        var dupArticle = await ProblemOf(await client.PostAsync("/api/admin/articles", Json(input)), HttpStatusCode.Conflict, ProblemCodes.Duplicate);
        Assert.NotNull(dupArticle["errors"]?["slug"]);

        Assert.True((await Body<ArticleRecord>(await client.PostAsync("/api/admin/articles/test-clanek/approve", Json(new Approval(true))))).Approved);
        Assert.Contains(await Body<List<ArticleRecord>>(await client.GetAsync("/api/admin/articles?approved=true")), a => a.Slug == "test-clanek");

        var updated = await client.PutAsync("/api/admin/articles/test-clanek", Json(input with { Title = "Nový titulek" }));
        var record = await Body<ArticleRecord>(updated);
        Assert.False(record.Approved);
        Assert.Equal("Nový titulek", (await Body<ArticleRecord>(await client.GetAsync("/api/admin/articles/test-clanek"))).Title);

        await ProblemOf(await client.PutAsync("/api/admin/articles/jiny", Json(input)), HttpStatusCode.BadRequest, ProblemCodes.Invalid);
        await ProblemOf(await client.GetAsync("/api/admin/articles/nic"), HttpStatusCode.NotFound, ProblemCodes.NotFound);
        await ProblemOf(await client.PostAsync("/api/admin/articles", Json(input with { Slug = "Bad Slug" })), HttpStatusCode.BadRequest, ProblemCodes.Invalid);
    }

    [Fact]
    public async Task Stat_lifecycle()
    {
        var client = _factory.CreateAdminClient();
        var stat = AdminTestData.Stat("test-stat-life");

        var created = await client.PostAsync("/api/admin/stats", Json(stat));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        await ProblemOf(await client.PostAsync("/api/admin/stats", Json(stat)), HttpStatusCode.Conflict, ProblemCodes.Duplicate);

        Assert.True((await Body<StatRecord>(await client.PostAsync($"/api/admin/stats/{stat.Id}/approve", Json(new Approval(true))))).Approved);
        var updated = await Body<StatRecord>(await client.PutAsync($"/api/admin/stats/{stat.Id}", Json(stat with { Value = "43 %" })));
        Assert.False(updated.Approved);
        Assert.Equal("43 %", updated.Value);

        var unapproved = await Body<List<StatRecord>>(await client.GetAsync("/api/admin/stats?approved=false"));
        Assert.Contains(unapproved, s => s.Id == stat.Id);
        await ProblemOf(await client.PostAsync("/api/admin/stats", Json(stat with { Id = "s2", SourceUrl = "nope" })),
            HttpStatusCode.BadRequest, ProblemCodes.Invalid);
        await ProblemOf(await client.PostAsync("/api/admin/stats", Json(stat with { Id = "s3", Label = "podvody přes Revolut" })),
            HttpStatusCode.BadRequest, ProblemCodes.RealBrand);
    }
}

public sealed class DisabledAdminTests : IClassFixture<DisabledAdminApiFactory>
{
    private readonly DisabledAdminApiFactory _factory;

    public DisabledAdminTests(DisabledAdminApiFactory factory) => _factory = factory;

    [Theory]
    [InlineData("")]
    [InlineData("test-admin-token")]
    public async Task Empty_configured_token_disables_admin(string token)
    {
        var client = _factory.CreateClient();
        if (token.Length > 0)
            client.DefaultRequestHeaders.Add("X-Admin-Token", token);
        var response = await client.GetAsync("/api/admin/stats");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
