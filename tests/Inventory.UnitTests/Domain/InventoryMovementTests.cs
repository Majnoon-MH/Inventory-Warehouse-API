using Inventory.Domain.Entities;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;

namespace Inventory.UnitTests.Domain;

public sealed class InventoryMovementTests
{
    private readonly Guid _warehouseId = Guid.NewGuid();
    private readonly Guid _productId = Guid.NewGuid();

    [Fact]
    public void Create_AdjustmentWithoutReason_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => InventoryMovement.Create(
            _warehouseId, _productId, MovementType.Adjustment, -5m, 10m, "user-1", reason: "  "));
    }

    [Fact]
    public void Create_ZeroDelta_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => InventoryMovement.Create(
            _warehouseId, _productId, MovementType.StockIn, 0m, 10m, "user-1"));
    }

    [Fact]
    public void CreateReversal_ValidOriginal_NegatesDeltaAndLinksOriginal()
    {
        var original = InventoryMovement.Create(
            _warehouseId, _productId, MovementType.StockIn, 30m, 30m, "user-1");

        var reversal = InventoryMovement.CreateReversal(original, 0m, "admin-1", "Wrong receipt");

        Assert.Equal(MovementType.Reversal, reversal.MovementType);
        Assert.Equal(-30m, reversal.QuantityDelta);
        Assert.Equal(original.Id, reversal.ReversedMovementId);
    }

    [Fact]
    public void CreateReversal_OfReversal_ThrowsConflictException()
    {
        var original = InventoryMovement.Create(
            _warehouseId, _productId, MovementType.StockIn, 30m, 30m, "user-1");
        var reversal = InventoryMovement.CreateReversal(original, 0m, "admin-1", "Wrong receipt");

        Assert.Throws<ConflictException>(() =>
            InventoryMovement.CreateReversal(reversal, 30m, "admin-1", "Undo undo"));
    }

    [Fact]
    public void CreateReversal_OfTransferMovement_ThrowsConflictException()
    {
        var transferOut = InventoryMovement.Create(
            _warehouseId, _productId, MovementType.TransferOut, -10m, 20m, "user-1", "Transfer", Guid.NewGuid());

        Assert.Throws<ConflictException>(() =>
            InventoryMovement.CreateReversal(transferOut, 30m, "admin-1", "Invalid single-leg reversal"));
    }
}
