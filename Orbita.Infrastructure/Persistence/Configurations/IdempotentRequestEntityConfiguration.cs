using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orbita.Infrastructure.Entities;

namespace Orbita.Infrastructure.Persistence.Configurations;

public sealed class IdempotentRequestEntityConfiguration : IEntityTypeConfiguration<IdempotentRequestEntity>
{
    public void Configure(EntityTypeBuilder<IdempotentRequestEntity> b)
    {
        b.ToTable("IdempotentRequests");
        b.HasKey(x => new { x.UserId, x.Operation, x.Key });
        b.Property(x => x.Operation).HasMaxLength(80);
        b.Property(x => x.Key).HasMaxLength(128);
        b.Property(x => x.PayloadHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        b.Property(x => x.Body).HasColumnType("text");
        b.HasIndex(x => x.CreatedAt);
        b.HasOne<UserEntity>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
