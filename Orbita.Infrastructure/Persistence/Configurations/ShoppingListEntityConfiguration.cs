using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public class ShoppingListEntityConfiguration : IEntityTypeConfiguration<ShoppingListEntity>
{
    public void Configure(EntityTypeBuilder<ShoppingListEntity> b)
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

        b.Property(x => x.IsFromBalance)
            .IsRequired();

        b.Property(x => x.Pinned)
            .IsRequired();

        b.Property(x => x.CreatedAt)
            .IsRequired();

        b.HasMany(x => x.Items)
            .WithOne(x => x.List)
            .HasForeignKey(x => x.ListId)
            .OnDelete(DeleteBehavior.Cascade);

        b.Property(x => x.UsesAccountLedger).IsRequired();
        b.Property(x => x.AccountId).IsRequired(false);
        b.HasOne<AccountEntity>().WithMany()
            .HasForeignKey(x => new { x.AccountId, x.TeamId })
            .HasPrincipalKey(x => new { x.Id, x.TeamId })
            .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("ShoppingLists", table => table.HasCheckConstraint(
            "CK_ShoppingLists_AccountLedger_Source",
            "(NOT \"UsesAccountLedger\" AND \"AccountId\" IS NULL) OR " +
            "(\"UsesAccountLedger\" AND \"IsFromBalance\" = (\"AccountId\" IS NOT NULL))"));

        b.HasIndex(x => x.TeamId);
    }
}
