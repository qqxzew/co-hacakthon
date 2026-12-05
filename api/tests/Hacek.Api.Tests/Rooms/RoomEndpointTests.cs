using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Tests.Rooms;

public sealed class RoomEndpointTests : IAsyncLifetime
{
    private RoomTestHost _host = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _host = await RoomTestHost.StartAsync();
        _client = _host.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _host.DisposeAsync();
    }

    private Task<HttpResponseMessage> Post(string json) =>
        _client.PostAsync("/api/rooms", new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task<string?> ProblemCode(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("code").GetString();
    }

    private const string ValidBody = """{"grade":8,"quizMinutes":20,"trapsEnabled":true,"sound":true,"dpaAccepted":true}""";

    [Fact]
    public async Task Create_room_is_503_unavailable_at_the_room_limit()
    {
        await using var host = await RoomTestHost.StartAsync(o => o.MaxRooms = 1);
        using var client = host.CreateClient();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync("/api/rooms", new StringContent(ValidBody, Encoding.UTF8, "application/json"))).StatusCode);

        var refused = await client.PostAsync("/api/rooms", new StringContent(ValidBody, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        Assert.Equal("unavailable", await ProblemCode(refused));
        Assert.Equal(1, host.Registry.Count);
    }

    [Fact]
    public async Task Create_room_is_429_rate_limited_per_client()
    {
        await using var host = await RoomTestHost.StartAsync(o => o.RoomCreatesPerMinute = 2);
        using var client = host.CreateClient();
        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsync("/api/rooms", new StringContent(ValidBody, Encoding.UTF8, "application/json"))).StatusCode);

        var refused = await client.PostAsync("/api/rooms", new StringContent(ValidBody, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("rateLimited", await ProblemCode(refused));
        Assert.Equal(2, host.Registry.Count);

        // Contract v1.3: retryAfter (whole seconds, ≥ 1) in the body and the same value in Retry-After.
        var body = System.Text.Json.Nodes.JsonNode.Parse(await refused.Content.ReadAsStringAsync())!;
        var retryAfter = body["retryAfter"]!.GetValue<int>();
        Assert.InRange(retryAfter, 1, 60);
        Assert.Equal(TimeSpan.FromSeconds(retryAfter), refused.Headers.RetryAfter?.Delta);
    }

    [Fact]
    public async Task Create_room_is_201_with_code_tokens_and_join_url()
    {
        var response = await Post("""{"grade":8,"quizMinutes":20,"trapsEnabled":true,"sound":true,"dpaAccepted":true}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<RoomCreated>(HacekJson.Options);
        Assert.NotNull(created);
        Assert.Matches("^[A-HJ-NP-Z2-9]{6}$", created.Code);
        Assert.Equal(22, created.HostToken.Length);
        Assert.Equal(22, created.TeacherToken.Length);
        Assert.Equal($"https://hacek.example/play/{created.Code}", created.JoinUrl);
        Assert.Equal($"/api/rooms/{created.Code}", response.Headers.Location?.OriginalString);
        Assert.NotNull(_host.Registry.TryGet(created.Code));

        // Exactly the contract keys.
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(["code", "hostToken", "joinUrl", "teacherToken"], doc.RootElement.EnumerateObject().Select(p => p.Name).Order());
    }

    [Theory]
    [InlineData("""{"grade":6,"quizMinutes":20,"trapsEnabled":true,"sound":true,"dpaAccepted":true}""")]
    [InlineData("""{"grade":10,"quizMinutes":20,"trapsEnabled":true,"sound":true,"dpaAccepted":true}""")]
    [InlineData("""{"grade":8,"quizMinutes":9,"trapsEnabled":true,"sound":true,"dpaAccepted":true}""")]
    [InlineData("""{"grade":8,"quizMinutes":26,"trapsEnabled":true,"sound":true,"dpaAccepted":true}""")]
    [InlineData("""{"grade":8,"quizMinutes":20,"trapsEnabled":true,"sound":true}""")]
    [InlineData("""{"grade":"8","quizMinutes":20,"trapsEnabled":true,"sound":true,"dpaAccepted":true}""")]
    [InlineData("""{"grade":8,"quizMinutes":20,"trapsEnabled":true,"sound":true,"dpaAccepted":true,"extra":1}""")]
    [InlineData("not json")]
    public async Task Invalid_settings_are_400_invalid(string body)
    {
        var response = await Post(body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid", await ProblemCode(response));
        Assert.Equal(0, _host.Registry.Count);
    }

    [Fact]
    public async Task Dpa_not_accepted_is_400_dpa_required()
    {
        var response = await Post("""{"grade":8,"quizMinutes":20,"trapsEnabled":true,"sound":true,"dpaAccepted":false}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("dpaRequired", await ProblemCode(response));
        Assert.Equal(0, _host.Registry.Count);
    }

    [Theory]
    [InlineData("ZZZZZZ")]   // well-formed, unknown
    [InlineData("K7M2Q")]    // malformed
    [InlineData("K7M2QI")]   // ambiguous character
    public async Task Get_unknown_or_malformed_room_is_404_not_found(string code)
    {
        var response = await _client.GetAsync($"/api/rooms/{code}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("notFound", await ProblemCode(response));
    }

    [Fact]
    public async Task Get_closed_room_is_404_not_found()
    {
        var created = await CreateAsync();
        var room = _host.Registry.TryGet(created.Code)!;
        _host.Registry.RoomClosed(new RoomClosure(created.Code, Task.CompletedTask));
        await room.DisposeAsync();

        var response = await _client.GetAsync($"/api/rooms/{created.Code}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("notFound", await ProblemCode(response));
    }

    [Fact(Skip = RoomTestHost.NeedsRoomHandlers)]
    public async Task Get_room_is_200_room_info_also_lower_case()
    {
        var created = await CreateAsync();

        var response = await _client.GetAsync($"/api/rooms/{created.Code.ToLowerInvariant()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var info = await response.Content.ReadFromJsonAsync<RoomInfo>(HacekJson.Options);
        Assert.Equal(new RoomInfo(created.Code, Phase.Lobby, 0, true), info);
    }

    [Fact(Skip = RoomTestHost.NeedsRoomHandlers)]
    public async Task Get_restores_a_room_from_its_snapshot()
    {
        var state = Game.TestKit.NewState(players: 2);
        state.ExpiresAt = DateTimeOffset.UtcNow.AddHours(1);
        await _host.Snapshots.SaveAsync(state.Code, RoomStateJson.Serialize(state), state.ExpiresAt, CancellationToken.None);

        var response = await _client.GetAsync($"/api/rooms/{state.Code}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new RoomInfo(state.Code, Phase.Lobby, 2, true), await response.Content.ReadFromJsonAsync<RoomInfo>(HacekJson.Options));
        Assert.NotNull(_host.Registry.TryGet(state.Code));
    }

    private async Task<RoomCreated> CreateAsync()
    {
        var response = await Post("""{"grade":7,"quizMinutes":10,"trapsEnabled":false,"sound":false,"dpaAccepted":true}""");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RoomCreated>(HacekJson.Options))!;
    }
}
