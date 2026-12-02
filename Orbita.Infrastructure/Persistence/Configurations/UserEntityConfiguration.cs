using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public class UserEntityConfiguration : IEntityTypeConfiguration<UserEntity>
{
    public void Configure(EntityTypeBuilder<UserEntity> b)
    {
        b.HasKey(x => x.Id);
        b.HasOne<AccountEntity>().WithMany()
            .HasForeignKey(x => new { x.DefaultAccountId, x.TeamId })
            .HasPrincipalKey(x => new { x.Id, x.TeamId }).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("AspNetUsers", table => table.HasCheckConstraint(
            "CK_Users_DefaultAccount_Team", "\"DefaultAccountId\" IS NULL OR \"TeamId\" IS NOT NULL"));
    }
}
