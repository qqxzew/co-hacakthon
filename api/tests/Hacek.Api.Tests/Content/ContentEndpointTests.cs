using System.Net;
using System.Text.Json;
using Hacek.Api.Features.Articles;
using Hacek.Api.Features.Faq;
using Hacek.Api.Features.News;
using Hacek.Api.Features.Stats;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static Hacek.Api.Tests.Content.ContentTestData;

namespace Hacek.Api.Tests.Content;

/// <summary>The offline API with IContentCatalog replaced by a fixed snapshot (no database).</summary>
public sealed class ContentApiFactory : OfflineApiFactory
{
    public static readonly ContentSnapshot Content = Snapshot(
        articles: [Article("zeta", World.Gaming, Trigger.Reward), Article("alfa", World.Sms), Article("beta", World.Sms, Trigger.Urgency)],
        stats: [new StatDef("s2", "2", "druhý", "https://example.cz/2"), new StatDef("s1", "1", "první", "https://example.cz/1")],
        news:
        [
            News("n-old", new DateOnly(2026, 1, 10)),
            News("n-new-b", new DateOnly(2026, 11, 25)),
            News("n-new-a", new DateOnly(2026, 11, 25)),
            News("n-mid", new DateOnly(2026, 6, 1)),
        ],
        faq:
        [
            Faq("s-1", FaqAudience.Student, 1),
            Faq("t-2", FaqAudience.Teacher, 2),
            Faq("p-1", FaqAudience.Parent, 1),
            Faq("t-1", FaqAudience.Teacher, 1),
        ]);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IContentCatalog>();
            services.AddSingleton<IContentCatalog>(new FakeCatalog(Content));
        });
    }
}

public sealed class ContentEndpointTests(ContentApiFactory factory) : IClassFixture<ContentApiFactory>
{
    private async Task<(HttpStatusCode Status, JsonElement Body, string? MediaType)> GetAsync(string url)
    {
        using var response = await factory.CreateClient().GetAsync(url);
        var text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, JsonDocument.Parse(text).RootElement.Clone(), response.Content.Headers.ContentType?.MediaType);
    }

    private static T Strict<T>(JsonElement body) => body.Deserialize<T>(HacekJson.Options)!;

    private static string[] Strings(JsonElement array, string key) =>
        [.. array.EnumerateArray().Select(e => e.GetProperty(key).GetString()!)];

    [Fact]
    public async Task Articles_list_is_summaries_in_slug_order()
    {
        var (status, body, _) = await GetAsync("/api/articles");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(["alfa", "beta", "zeta"], Strings(body, "slug"));
        // Strict deserialization: exactly the ArticleSummary keys, nothing of the article body.
        Assert.Equal(3, Strict<List<ArticleSummary>>(body).Count);
        var keys = body[0].EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal);
        Assert.Equal(["lead", "slug", "title", "trick", "world"], keys);
    }

    [Fact]
    public async Task Articles_filter_by_world()
    {
        var (_, body, _) = await GetAsync("/api/articles?world=sms");
        Assert.Equal(["alfa", "beta"], Strings(body, "slug"));
        (_, body, _) = await GetAsync("/api/articles?world=easyMoney");
        Assert.Equal(0, body.GetArrayLength());
    }

    [Theory]
    [InlineData("/api/articles?world=SMS")]
    [InlineData("/api/articles?world=nope")]
    [InlineData("/api/faq?audience=Teacher")]
    [InlineData("/api/news?limit=0")]
    [InlineData("/api/news?limit=51")]
    [InlineData("/api/news?limit=abc")]
    public async Task Bad_query_values_are_400_invalid(string url)
    {
        var (status, body, mediaType) = await GetAsync(url);
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("application/problem+json", mediaType);
        Assert.Equal("invalid", body.GetProperty("code").GetString());
        Assert.False(body.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Article_detail_is_the_exact_article_shape()
    {
        var (status, body, _) = await GetAsync("/api/articles/beta");
        Assert.Equal(HttpStatusCode.OK, status);
        var article = Strict<Article>(body);
        Assert.Equal("beta", article.Slug);
        Assert.Equal(Now, article.UpdatedAt);
        Assert.False(body.TryGetProperty("approved", out _));
        Assert.Equal("2026-12-05T09:00:00.000Z", body.GetProperty("updatedAt").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("realCase").ValueKind);
    }

    [Fact]
    public async Task Unknown_article_is_404_not_found()
    {
        var (status, body, mediaType) = await GetAsync("/api/articles/neexistuje");
        Assert.Equal(HttpStatusCode.NotFound, status);
        Assert.Equal("application/problem+json", mediaType);
        Assert.Equal("notFound", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Stats_keep_content_order()
    {
        var (status, body, _) = await GetAsync("/api/stats");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(["s2", "s1"], Strings(body, "id"));
        Assert.Equal(2, Strict<List<Stat>>(body).Count);
        Assert.Equal(["id", "label", "sourceUrl", "value"], body[0].EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task News_newest_first_with_limit()
    {
        var (status, body, _) = await GetAsync("/api/news");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(["n-new-a", "n-new-b", "n-mid", "n-old"], Strings(body, "id"));
        Assert.Equal("2026-11-25", body[0].GetProperty("publishedAt").GetString());
        Assert.Equal(JsonValueKind.Null, body[0].GetProperty("world").ValueKind);
        Assert.Equal(4, Strict<List<NewsItem>>(body).Count);

        (_, body, _) = await GetAsync("/api/news?limit=2");
        Assert.Equal(["n-new-a", "n-new-b"], Strings(body, "id"));
        (_, body, _) = await GetAsync("/api/news?limit=50");
        Assert.Equal(4, body.GetArrayLength());
    }

    [Fact]
    public async Task Faq_sorted_by_audience_then_order()
    {
        var (status, body, _) = await GetAsync("/api/faq");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(["t-1", "t-2", "p-1", "s-1"], Strings(body, "id"));
        Assert.Equal(4, Strict<List<FaqItem>>(body).Count);

        (_, body, _) = await GetAsync("/api/faq?audience=teacher");
        Assert.Equal(["t-1", "t-2"], Strings(body, "id"));
        Assert.All(body.EnumerateArray(), e => Assert.Equal("teacher", e.GetProperty("audience").GetString()));
    }
}

/// <summary>The endpoints over the real JSON catalog: the seed served end to end.</summary>
public sealed class SeedContentApiFactory : OfflineApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IContentCatalog>();
            services.AddSingleton<IContentCatalog>(new JsonContentCatalog(RepoContentDirectory));
        });
    }
}

public sealed class SeedContentEndpointTests(SeedContentApiFactory factory) : IClassFixture<SeedContentApiFactory>
{
    [Theory]
    [InlineData("/api/articles")]
    [InlineData("/api/stats")]
    [InlineData("/api/news")]
    [InlineData("/api/faq")]
    public async Task Seed_lists_are_served(string url)
    {
        using var response = await factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.GetArrayLength() > 0);
    }

    [Fact]
    public async Task Every_seed_article_round_trips_strictly()
    {
        var client = factory.CreateClient();
        var list = JsonSerializer.Deserialize<List<ArticleSummary>>(await client.GetStringAsync("/api/articles"), HacekJson.Options)!;
        foreach (var summary in list)
        {
            var article = JsonSerializer.Deserialize<Article>(await client.GetStringAsync($"/api/articles/{summary.Slug}"), HacekJson.Options)!;
            Assert.Equal(summary.Slug, article.Slug);
            Assert.NotEmpty(article.FlagZoneIds);
        }
    }
}
