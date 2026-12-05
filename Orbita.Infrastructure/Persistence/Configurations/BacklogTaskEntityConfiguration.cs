using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public class BacklogTaskEntityConfiguration : IEntityTypeConfiguration<BacklogTaskEntity>
{
    public void Configure(EntityTypeBuilder<BacklogTaskEntity> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.IsRoutine).IsRequired().HasDefaultValue(false);
        b.HasIndex(x => x.RoutineSourceTaskId).IsUnique().HasFilter("\"RoutineSourceTaskId\" IS NOT NULL");
        b.ToTable("BacklogTasks", table => table.HasCheckConstraint("CK_BacklogTasks_RoutineSource",
            "(\"RoutineSourceTaskId\" IS NULL) = (\"RoutineSourceWeekId\" IS NULL)"));
        // Audit IDs deliberately have no live-row FK: deleting old work must not erase a successor's provenance.
        b.Property(x => x.RoutineSourceTaskId).Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Throw);
        b.Property(x => x.RoutineSourceWeekId).Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Throw);

        b.Property(x => x.Id)
            .ValueGeneratedNever();

        b.Property(x => x.Title)
            .HasMaxLength(200)
            .IsRequired();

        b.Property(x => x.Priority)
            .HasConversion<int>()
            .IsRequired();

        b.Property(x => x.Description)
            .HasMaxLength(4000)
            .IsRequired();

        b.Property(x => x.CreatorId)
            .IsRequired();

        b.Property(x => x.TeamId)
            .IsRequired();

        b.Property(x => x.CreatedAt)
            .IsRequired();

        b.Property(x => x.InWeek)
            .IsRequired();

        b.Property(x => x.IsCompleted)
            .IsRequired();

        b.Property(x => x.IsArchived)
            .IsRequired()
            .HasDefaultValue(false);

        b.Property(x => x.DueDate)
            .IsRequired(false);

        b.Property(x => x.EstimateMinutes)
            .IsRequired(false);

        b.Property(x => x.OverdueNotifiedAt)
            .IsRequired(false);

        b.HasIndex(x => x.TeamId);
        b.HasIndex(x => new { x.IsCompleted, x.InWeek });
        b.HasIndex(x => x.IsArchived);
        b.HasIndex(x => x.DueDate);
    }
}