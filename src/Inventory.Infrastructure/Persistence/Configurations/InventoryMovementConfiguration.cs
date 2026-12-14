using Inventory.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inventory.Infrastructure.Persistence.Configurations;

public sealed class InventoryMovementConfiguration : IEntityTypeConfiguration<InventoryMovement>
{
    public void Configure(EntityTypeBuilder<InventoryMovement> builder)
    {
        builder.ToTable("InventoryMovements", t =>
        {
            t.HasCheckConstraint("CK_InventoryMovements_QuantityDelta_NonZero", "[QuantityDelta] <> 0");
            t.HasCheckConstraint("CK_InventoryMovements_BalanceAfter_NonNegative", "[BalanceAfter] >= 0");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.MovementType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.QuantityDelta).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.BalanceAfter).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.ReferenceType).HasMaxLength(32);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.PerformedByUserId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.OccurredAtUtc).IsRequired();

        builder.HasIndex(x => new { x.WarehouseId, x.ProductId, x.OccurredAtUtc })
            .HasDatabaseName("IX_InventoryMovements_Warehouse_Product_OccurredAt");

        builder.HasIndex(x => new { x.ReferenceType, x.ReferenceId })
            .HasDatabaseName("IX_InventoryMovements_Reference");

        builder.HasIndex(x => x.ReversedMovementId)
            .IsUnique()
            .HasFilter("[ReversedMovementId] IS NOT NULL");

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ReversedMovement)
            .WithMany()
            .HasForeignKey(x => x.ReversedMovementId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
