using Hacek.Database.Configurations;
using Hacek.Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hacek.Database;

/// <summary>Content (scenarios, articles, stats, brands, RAG chunks) plus the anonymous LEAN prior: class aggregates of
/// finished lessons (≥ 10 players, rounded, no ids). Never player, answer or per-child engine data: those live in
/// process memory and Redis only.</summary>
public sealed class HacekDbContext(DbContextOptions<HacekDbContext> options) : DbContext(options)
{
    public DbSet<Scenario> Scenarios => Set<Scenario>();
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<Stat> Stats => Set<Stat>();
    public DbSet<Brand> Brands => Set<Brand>();
    /// <summary>RAG chunks with a vector(2560) embedding (qwen3-embedding-4b), exact cosine search.</summary>
    public DbSet<Chunk> Chunks => Set<Chunk>();
    /// <summary>Anonymous class aggregates of finished lessons (LEAN engine prior).</summary>
    public DbSet<EngineLessonAggregate> EngineLessonAggregates => Set<EngineLessonAggregate>();

    /// <summary>The single place that configures the provider (runtime DI and design-time factory).</summary>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder.UseNpgsql(connectionString, npgsql => npgsql.UseVector());

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("vector");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HacekDbContext).Assembly);
        modelBuilder.ApplyConfiguration(new ChunkConfiguration());

        // One naming convention: lowercase snake_case tables (set in Configurations/) and columns, so raw
        // SQL (pgvector search) needs no quoted identifiers. Index/key names derive from these.
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties())
                property.SetColumnName(SnakeCase(property.Name));
    }

    /// <summary><c>FlagZoneIds</c> → <c>flag_zone_ids</c>.</summary>
    internal static string SnakeCase(string name)
    {
        var sb = new System.Text.StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                if (i > 0 && (char.IsLower(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]) && char.IsUpper(name[i - 1]))))
                    sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }
}
