using Hacek.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hacek.Database.Configurations;

internal sealed class ArticleConfiguration : IEntityTypeConfiguration<Article>
{
    public void Configure(EntityTypeBuilder<Article> b)
    {
        b.ToTable("articles");
        b.HasKey(x => x.Slug);
        b.Property(x => x.Slug).HasMaxLength(128);
        b.Property(x => x.World).HasMaxLength(32);
        b.Property(x => x.Trick).HasMaxLength(32);
        b.Property(x => x.Example).HasColumnType("jsonb");
        b.Property(x => x.RealCase).HasColumnType("jsonb");
        b.HasIndex(x => new { x.Approved, x.World });
    }
}
