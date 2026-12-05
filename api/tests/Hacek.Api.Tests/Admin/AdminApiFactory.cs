using Hacek.Api.Infrastructure.Admin;
using Hacek.Api.Infrastructure.Time;
using Hacek.Api.Tests.Infrastructure;
using Hacek.Database;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hacek.Api.Tests.Admin;

/// <summary>The offline API with the admin slice wired and HacekDbContext on EF InMemory.</summary>
public class AdminApiFactory : OfflineApiFactory
{
    public const string Token = "test-admin-token";

    private readonly string _dbName = "admin-" + Guid.NewGuid().ToString("N");

    public CountingContentChanged Changed { get; } = new();
    public FakeClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<HacekDbContext>>();
            services.RemoveAll<DbContextOptions>();
            foreach (var d in services.Where(d => d.ServiceType.IsGenericType
                         && d.ServiceType.GetGenericArguments().Contains(typeof(HacekDbContext))
                         && d.ServiceType.Name.StartsWith("IDbContextOptionsConfiguration", StringComparison.Ordinal)).ToList())
                services.Remove(d);
            services.AddDbContext<HacekDbContext>(o => o.UseInMemoryDatabase(_dbName)
                .ReplaceService<IModelCustomizer, InMemoryModelCustomizer>());

            services.AddSingleton<IContentChanged>(Changed);
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
            services.AddAdmin(new ConfigurationBuilder().Build());
        });
    }

    public HttpClient CreateAdminClient(string? token = Token)
    {
        var client = CreateClient();
        if (token is not null)
            client.DefaultRequestHeaders.Add(AdminToken.Header, token);
        return client;
    }
}

public sealed class DisabledAdminApiFactory : AdminApiFactory
{
    protected override IReadOnlyDictionary<string, string?> Overrides { get; } =
        new Dictionary<string, string?> { ["Admin:Token"] = "" };
}

public sealed class CountingContentChanged : IContentChanged
{
    private int _count;
    public int Count => _count;
    public void Notify() => Interlocked.Increment(ref _count);
}

/// <summary>InMemory can't map pgvector columns; the admin slice never touches them, so entities with
/// a Pgvector property (RAG chunks) are dropped from the test model.</summary>
internal sealed class InMemoryModelCustomizer(ModelCustomizerDependencies dependencies) : ModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        foreach (var entity in modelBuilder.Model.GetEntityTypes().ToList())
            if (entity.GetProperties().Any(p => p.ClrType.Namespace?.StartsWith("Pgvector", StringComparison.Ordinal) == true))
                modelBuilder.Ignore(entity.ClrType);
    }
}
