using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public class CalendarEventEntityConfiguration : IEntityTypeConfiguration<CalendarEventEntity>
{
    public void Configure(EntityTypeBuilder<CalendarEventEntity> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TeamId).IsRequired();
        b.Property(x => x.CreatorId).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.StartsAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        b.Property(x => x.EndsAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        b.Property(x => x.TimeZoneId).IsRequired();
        b.Property(x => x.Visibility).HasConversion<int>().IsRequired();
        b.Property(x => x.Color).HasConversion<int>().IsRequired();
        b.Property(x => x.Location).HasMaxLength(256).IsRequired(false);
        b.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        b.Property(x => x.Version).HasDefaultValue(1L).IsConcurrencyToken().IsRequired();

        b.HasOne<TeamEntity>().WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserEntity>().WithMany().HasForeignKey(x => x.CreatorId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TeamId, x.StartsAtUtc });

        b.ToTable("CalendarEvents", table =>
        {
            table.HasCheckConstraint("CK_CalendarEvents_Interval", "\"EndsAtUtc\" > \"StartsAtUtc\"");
            table.HasCheckConstraint("CK_CalendarEvents_Version", "\"Version\" > 0");
            table.HasCheckConstraint("CK_CalendarEvents_Visibility", "\"Visibility\" IN (1, 2)");
            table.HasCheckConstraint("CK_CalendarEvents_Color", "\"Color\" IN (0, 1, 2, 3, 4)");
            table.HasCheckConstraint("CK_CalendarEvents_Audit", "\"UpdatedAtUtc\" >= \"CreatedAtUtc\"");
        });
    }
}
