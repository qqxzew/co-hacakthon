using Hacek.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hacek.Database.Configurations;

internal sealed class EngineLessonAggregateConfiguration : IEntityTypeConfiguration<EngineLessonAggregate>
{
    public void Configure(EntityTypeBuilder<EngineLessonAggregate> b)
    {
        b.ToTable("engine_lesson_aggregates");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.Payload).HasColumnType("jsonb");
    }
}
