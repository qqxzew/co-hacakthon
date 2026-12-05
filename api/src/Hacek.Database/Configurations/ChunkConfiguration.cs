using Hacek.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hacek.Database.Configurations;

/// <summary>
/// Table <c>chunks</c> with a <c>vector(2560)</c> column (<see cref="Chunk.EmbeddingDimensions"/>).
/// The parameterless constructor is internal on purpose: <c>ApplyConfigurationsFromAssembly</c> only picks up
/// configurations with a public one, so this entity stays out of the model (and out of pending-migration
/// checks) until HacekDbContext opts in with <c>modelBuilder.ApplyConfiguration(new ChunkConfiguration())</c>
/// together with its migration.
/// </summary>
internal sealed class ChunkConfiguration : IEntityTypeConfiguration<Chunk>
{
    internal ChunkConfiguration() { }

    public void Configure(EntityTypeBuilder<Chunk> b)
    {
        b.ToTable("chunks");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasMaxLength(160);
        b.Property(x => x.Source).HasMaxLength(128);
        b.Property(x => x.SourceKind).HasMaxLength(16);
        b.Property(x => x.Title).HasMaxLength(256);
        b.Property(x => x.Hash).HasMaxLength(64);
        b.Property(x => x.Embedding).HasColumnType($"vector({Chunk.EmbeddingDimensions})");
        b.HasIndex(x => x.Source);
    }
}
