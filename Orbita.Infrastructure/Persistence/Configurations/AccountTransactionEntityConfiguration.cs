using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public class AccountTransactionEntityConfiguration : IEntityTypeConfiguration<AccountTransactionEntity>
{
    public void Configure(EntityTypeBuilder<AccountTransactionEntity> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.AccountId).IsRequired(false);
        b.Property(x => x.CreatorId).IsRequired();
        b.Property(x => x.TeamId).IsRequired();
        b.Property(x => x.CategoryId).IsRequired(false);

        b.Property(x => x.Title)
            .HasMaxLength(200)
            .IsRequired();

        b.Property(x => x.Amount)
            .HasColumnType("numeric(28,8)")
            .IsRequired();

        b.Property(x => x.Kind).HasConversion<int>().IsRequired();
        b.ToTable("AccountTransactions", table => table.HasCheckConstraint(
            "CK_AccountTransactions_Kind_Amount_AccountId",
            "(\"Kind\" = 1 AND \"Amount\" < 0) OR " +
            "(\"Kind\" = 2 AND \"Amount\" > 0) OR " +
            "(\"Kind\" IN (3, 4) AND \"Amount\" <> 0 AND \"AccountId\" IS NOT NULL)"));

        b.Property(x => x.CurrencyCode).HasMaxLength(10).IsRequired();
        b.Property(x => x.AmountRub).HasColumnType("numeric(28,8)");
        b.Property(x => x.RateToRub).HasColumnType("numeric(38,18)");
        b.Property(x => x.RateAt);
        b.Property(x => x.IsRateApproximate).IsRequired();

        b.HasOne<CurrencyEntity>()
            .WithMany()
            .HasForeignKey(x => x.CurrencyCode)
            .OnDelete(DeleteBehavior.Restrict);

        b.Property(x => x.OccurredOn).HasColumnType("date").IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();
        b.Property(x => x.UpdatedAt).IsRequired();

        b.HasOne(x => x.Account)
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => x.AccountId);
        b.HasIndex(x => new { x.TeamId, x.OccurredOn });
        b.HasIndex(x => new { x.AccountId, x.OccurredOn });
    }
}
