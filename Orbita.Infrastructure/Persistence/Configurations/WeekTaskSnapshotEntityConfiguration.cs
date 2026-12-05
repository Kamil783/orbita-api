using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public class WeekTaskSnapshotEntityConfiguration : IEntityTypeConfiguration<WeekTaskSnapshotEntity>
{
    public void Configure(EntityTypeBuilder<WeekTaskSnapshotEntity> b)
    {
        b.HasKey(x => new { x.WeekId, x.BacklogTaskId });
        b.Property(x => x.Data).HasColumnType("jsonb").IsRequired();
        b.HasOne<WeekEntity>().WithMany().HasForeignKey(x => x.WeekId).OnDelete(DeleteBehavior.Cascade);
    }
}
