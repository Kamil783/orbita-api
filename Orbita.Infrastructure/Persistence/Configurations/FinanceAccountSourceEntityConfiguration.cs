using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public sealed class FinanceAccountSourceEntityConfiguration : IEntityTypeConfiguration<FinanceAccountSourceEntity>
{
    public void Configure(EntityTypeBuilder<FinanceAccountSourceEntity> b)
    {
        b.ToTable("FinanceAccountSources");
        b.HasKey(x => x.AccountId);
        b.HasOne<AccountEntity>().WithMany()
            .HasForeignKey(x => new { x.AccountId, x.TeamId })
            .HasPrincipalKey(x => new { x.Id, x.TeamId }).OnDelete(DeleteBehavior.Cascade);
    }
}
