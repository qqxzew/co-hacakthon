using Hacek.Api.Infrastructure.Admin;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Content;
using Hacek.Database;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Hacek.Api.Tests.Content;

public sealed class ContentSetupTests
{
    [Fact]
    public async Task AddHacekContent_wires_the_fallback_catalog_seeder_and_cache_invalidation()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Content:Path"] = ContentTestData.RepoContentDirectory,
            ["Content:DbTimeoutMs"] = "3000",
        }).Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddOptions<DatabaseOptions>();
        services.AddSingleton<MigrationState>();
        services.AddDbContext<HacekDbContext>(o => HacekDbContext.Configure(o,
            "Host=127.0.0.1;Port=1;Database=hacek;Username=hacek;Password=test;Timeout=1"));
        services.AddHacekContent();
        await using var provider = services.BuildServiceProvider();

        var catalog = provider.GetRequiredService<IContentCatalog>();
        Assert.IsType<FallbackContentCatalog>(catalog);
        Assert.Equal(ContentTestData.RepoContentDirectory, provider.GetRequiredService<JsonContentCatalog>().Directory);
        Assert.Contains(provider.GetServices<IHostedService>(), s => s is ContentSeeder);

        var snapshot = await catalog.GetAsync(CancellationToken.None);
        Assert.Equal("json", snapshot.Source);   // closed port → JSON seed

        provider.GetRequiredService<IContentChanged>().Notify();
        Assert.NotSame(snapshot, await catalog.GetAsync(CancellationToken.None));
    }

    [Fact]
    public void Directory_wins_over_path_and_both_must_exist()
    {
        var dir = ContentTestData.RepoContentDirectory;
        Assert.Equal(dir, JsonContentCatalog.ResolveDirectory(new ContentOptions { Path = dir }));
        Assert.Equal(dir, JsonContentCatalog.ResolveDirectory(new ContentOptions { Directory = dir, Path = "/nonexistent" }));
        Assert.Throws<DirectoryNotFoundException>(() => JsonContentCatalog.ResolveDirectory(new ContentOptions { Path = "/nonexistent/hacek" }));
    }
}
