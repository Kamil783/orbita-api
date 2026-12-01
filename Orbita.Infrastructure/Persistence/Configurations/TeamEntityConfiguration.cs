using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public class TeamEntityConfiguration : IEntityTypeConfiguration<TeamEntity>
{
    public void Configure(EntityTypeBuilder<TeamEntity> b)
    {
        b.HasKey(x => x.Id);

        b.Property(x => x.Id)
            .ValueGeneratedNever();

        b.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        b.Property(x => x.CreatedAt)
            .IsRequired();

        b.Property(x => x.UpdatedAt)
            .IsRequired(false);

        b.HasMany(x => x.TeamMembers)
            .WithOne()
            .HasForeignKey(x => x.TeamId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        b.Property(x => x.FinanceAccountId).IsRequired(false);
        // The composite key also prevents binding an account from a different team.
        b.HasOne<AccountEntity>()
            .WithMany()
            .HasForeignKey(x => new { x.FinanceAccountId, x.Id })
            .HasPrincipalKey(x => new { x.Id, x.TeamId })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.FinanceAccountId).IsUnique()
            .HasFilter("\"FinanceAccountId\" IS NOT NULL");

        b.HasIndex(x => x.Id);
    }
}
