using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public class SavingsGoalEntityConfiguration : IEntityTypeConfiguration<SavingsGoalEntity>
{
    public void Configure(EntityTypeBuilder<SavingsGoalEntity> b)
    {
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)
            .ValueGeneratedNever();

        b.Property(x => x.CreatorId)
            .IsRequired();

        b.Property(x => x.TeamId)
            .IsRequired();

        b.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        b.Property(x => x.Target)
            .IsRequired();

        b.Property(x => x.Current)
            .IsRequired();

        b.Property(x => x.AccountId).IsRequired(false);
        b.HasOne(x => x.Account).WithMany()
            .HasForeignKey(x => new { x.AccountId, x.TeamId })
            .HasPrincipalKey(x => new { x.Id, x.TeamId })
            .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.AccountId).IsUnique().HasFilter("\"AccountId\" IS NOT NULL");

        b.HasIndex(x => x.TeamId);
    }
}
