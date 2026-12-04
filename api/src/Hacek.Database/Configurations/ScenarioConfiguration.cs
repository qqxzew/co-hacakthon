using Hacek.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hacek.Database.Configurations;

internal sealed class ScenarioConfiguration : IEntityTypeConfiguration<Scenario>
{
    public void Configure(EntityTypeBuilder<Scenario> b)
    {
        b.ToTable("scenarios");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasMaxLength(64);
        b.Property(x => x.Trigger).HasMaxLength(32);
        b.Property(x => x.World).HasMaxLength(32);
        b.Property(x => x.CorrectOptionId).HasMaxLength(64);
        b.Property(x => x.Options).HasColumnType("jsonb");
        b.Property(x => x.Breakdown).HasColumnType("jsonb");
        b.Property(x => x.Content).HasColumnType("jsonb");
        // Rounds load approved scenarios by world/trigger.
        b.HasIndex(x => new { x.Approved, x.World, x.Trigger });
    }
}
