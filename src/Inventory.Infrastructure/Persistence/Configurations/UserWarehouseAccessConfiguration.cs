using Inventory.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inventory.Infrastructure.Persistence.Configurations;

public sealed class UserWarehouseAccessConfiguration : IEntityTypeConfiguration<UserWarehouseAccess>
{
    public void Configure(EntityTypeBuilder<UserWarehouseAccess> builder)
    {
        builder.ToTable("UserWarehouseAccess");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.UserId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.AssignedByUserId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.AssignedAtUtc).IsRequired();

        builder.HasIndex(x => new { x.UserId, x.WarehouseId }).IsUnique();

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
