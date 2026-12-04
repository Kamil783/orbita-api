using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public class AccountBalanceSnapshotEntityConfiguration : IEntityTypeConfiguration<AccountBalanceSnapshotEntity>
{
    public void Configure(EntityTypeBuilder<AccountBalanceSnapshotEntity> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TeamId, x.PeriodStart }).IsUnique();
        b.Property(x => x.PeriodStart).HasColumnType("date");
        b.Property(x => x.TotalRub).HasColumnType("numeric");
        b.HasOne<TeamEntity>().WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.SnapshotId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class AccountBalanceSnapshotItemEntityConfiguration : IEntityTypeConfiguration<AccountBalanceSnapshotItemEntity>
{
    public void Configure(EntityTypeBuilder<AccountBalanceSnapshotItemEntity> b)
    {
        b.HasKey(x => new { x.SnapshotId, x.AccountId });
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(10).IsRequired();
        b.Property(x => x.Balance).HasColumnType("numeric(28,8)");
        b.Property(x => x.RateToRub).HasColumnType("numeric(28,8)");
        // Retain the same decimal result as Currency.ConvertToRub and the live total, without extra rounding.
        b.Property(x => x.BalanceRub).HasColumnType("numeric");
    }
}
