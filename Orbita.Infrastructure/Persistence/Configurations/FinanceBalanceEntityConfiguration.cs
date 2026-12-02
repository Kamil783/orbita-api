using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public class FinanceBalanceEntityConfiguration : IEntityTypeConfiguration<FinanceBalanceEntity>
{
    public void Configure(EntityTypeBuilder<FinanceBalanceEntity> b)
    {
        b.HasKey(x => x.TeamId);
        b.HasOne<AccountEntity>().WithMany()
            .HasForeignKey(x => new { x.CurrentAccountId, x.TeamId })
            .HasPrincipalKey(x => new { x.Id, x.TeamId }).OnDelete(DeleteBehavior.Restrict);

        b.Property(x => x.TeamId)
            .ValueGeneratedNever();

        b.Property(x => x.Balance)
            .IsRequired();

        b.Property(x => x.PreviousMonthBalance)
            .IsRequired();

        b.Property(x => x.LastMonthClosedAt)
            .IsRequired(false);

        b.Property(x => x.UpdatedAt)
            .IsRequired();
    }
}
