using System.Net;
using System.Net.Http.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Tests.Infrastructure;
using Hacek.Engine;
using Microsoft.Extensions.DependencyInjection;

namespace Hacek.Api.Tests.Game.E2E;

/// <summary>Program.cs wiring with Postgres and Redis down (closed ports): the game services resolve, a room can be
/// created (content falls back to JSON, snapshots to memory) and read back.</summary>
public sealed class ProgramWiringTests(OfflineApiFactory factory) : IClassFixture<OfflineApiFactory>
{
    [Fact]
    public void Game_services_resolve_from_the_real_container()
    {
        var sp = factory.Services;
        Assert.NotNull(sp.GetRequiredService<RoomRegistry>());
        Assert.Same(sp.GetRequiredService<RoomRegistry>(), sp.GetRequiredService<IRoomLifetime>());
        Assert.IsType<ResilientSnapshotStore>(sp.GetRequiredService<ISnapshotStore>());
        // Native when libhacek_engine.so sits next to Hacek.Engine.dll (the API image), else the managed fallback.
        Assert.Matches("^(managed|native):", sp.GetRequiredService<IEngine>().Name);
        Assert.NotNull(sp.GetRequiredService<IRoomFactory>());
        Assert.NotNull(sp.GetRequiredService<HubRateLimiter>());

        // One admin write must reach both the content cache and the RAG indexer.
        Assert.Equal("ContentChangedBroadcaster", sp.GetRequiredService<Hacek.Api.Infrastructure.Admin.IContentChanged>().GetType().Name);
        var observers = sp.GetServices<Hacek.Api.Infrastructure.Admin.IContentChangeObserver>().Select(o => o.GetType().Name).ToList();
        Assert.Contains("CatalogContentChanged", observers);
        Assert.Contains("RagIndexer", observers);
    }

    [Fact]
    public async Task Create_and_get_a_room_without_database_or_redis()
    {
        using var http = factory.CreateClient();
        var created = await http.PostAsJsonAsync("/api/rooms", new CreateRoom(8, 20, true, true, true), HacekJson.Options);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var room = (await created.Content.ReadFromJsonAsync<RoomCreated>(HacekJson.Options))!;

        var info = await http.GetFromJsonAsync<RoomInfo>($"/api/rooms/{room.Code}", HacekJson.Options);
        Assert.Equal(new RoomInfo(room.Code, Phase.Lobby, 0, true), info);
    }
}
