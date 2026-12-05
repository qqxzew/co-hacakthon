using Hacek.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace Hacek.Api.Tests.Check;

/// <summary>The chunks mapping and the pgvector search translate to SQL (no database needed).</summary>
public sealed class ChunkModelTests
{
    private sealed class ProbeContext(DbContextOptions<ProbeContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var type = typeof(Chunk).Assembly.GetType("Hacek.Database.Configurations.ChunkConfiguration", throwOnError: true)!;
            modelBuilder.ApplyConfiguration((IEntityTypeConfiguration<Chunk>)Activator.CreateInstance(type, nonPublic: true)!);
        }
    }

    [Fact]
    public void Cosine_search_translates_to_pgvector_operator_on_a_2560_column()
    {
        var options = new DbContextOptionsBuilder<ProbeContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=x;Username=x", o => o.UseVector()).Options;
        using var db = new ProbeContext(options);
        var vector = new Vector(new float[Chunk.EmbeddingDimensions]);

        var sql = db.Set<Chunk>().Where(c => c.Embedding != null).OrderBy(c => c.Embedding!.CosineDistance(vector)).Take(6).ToQueryString();

        Assert.Contains("<=>", sql);
        Assert.Contains("LIMIT", sql);
        Assert.Equal("vector(2560)", db.Model.FindEntityType(typeof(Chunk))!.FindProperty(nameof(Chunk.Embedding))!.GetColumnType());
        Assert.Equal("chunks", db.Model.FindEntityType(typeof(Chunk))!.GetTableName());
    }
}
