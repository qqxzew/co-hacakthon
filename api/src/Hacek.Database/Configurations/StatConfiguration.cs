using Hacek.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hacek.Database.Configurations;

internal sealed class StatConfiguration : IEntityTypeConfiguration<Stat>
{
    public void Configure(EntityTypeBuilder<Stat> b)
    {
        b.ToTable("stats");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasMaxLength(64);
    }
}
