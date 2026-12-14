using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;

namespace Inventory.Domain.Entities;

public sealed class InventoryMovement
{
    private InventoryMovement() { }

    private InventoryMovement(
        Guid warehouseId,
        Guid productId,
        MovementType movementType,
        decimal quantityDelta,
        decimal balanceAfter,
        string performedByUserId,
        string? referenceType,
        Guid? referenceId,
        Guid? reversedMovementId,
        string? reason)
    {
        if (warehouseId == Guid.Empty)
            throw new DomainException("WarehouseId is required.");
        if (productId == Guid.Empty)
            throw new DomainException("ProductId is required.");

        var normalizedDelta = decimal.Round(quantityDelta, 4, MidpointRounding.AwayFromZero);
        var normalizedBalance = decimal.Round(balanceAfter, 4, MidpointRounding.AwayFromZero);

        if (normalizedDelta == 0m)
            throw new DomainException("Movement quantity delta cannot be zero.");
        if (normalizedBalance < 0m)
            throw new DomainException("BalanceAfter cannot be negative.");
        if (string.IsNullOrWhiteSpace(performedByUserId))
            throw new DomainException("PerformedByUserId is required.");
        if (movementType == MovementType.Adjustment && string.IsNullOrWhiteSpace(reason))
            throw new DomainException("A reason is required for stock adjustments.");
        if (movementType == MovementType.Reversal && reversedMovementId is null)
            throw new DomainException("ReversedMovementId is required for reversals.");

        Id = Guid.NewGuid();
        WarehouseId = warehouseId;
        ProductId = productId;
        MovementType = movementType;
        QuantityDelta = normalizedDelta;
        BalanceAfter = normalizedBalance;
        PerformedByUserId = performedByUserId.Trim();
        ReferenceType = string.IsNullOrWhiteSpace(referenceType) ? null : referenceType.Trim();
        ReferenceId = referenceId;
        ReversedMovementId = reversedMovementId;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        OccurredAtUtc = DateTime.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Warehouse Warehouse { get; private set; } = null!;
    public Guid ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public MovementType MovementType { get; private set; }
    public decimal QuantityDelta { get; private set; }
    public decimal BalanceAfter { get; private set; }
    public string? ReferenceType { get; private set; }
    public Guid? ReferenceId { get; private set; }
    public Guid? ReversedMovementId { get; private set; }
    public InventoryMovement? ReversedMovement { get; private set; }
    public string? Reason { get; private set; }
    public string PerformedByUserId { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }

    public static InventoryMovement Create(
        Guid warehouseId,
        Guid productId,
        MovementType movementType,
        decimal quantityDelta,
        decimal balanceAfter,
        string performedByUserId,
        string? referenceType = null,
        Guid? referenceId = null,
        string? reason = null)
        => new(warehouseId, productId, movementType, quantityDelta, balanceAfter, performedByUserId, referenceType, referenceId, null, reason);

    public static InventoryMovement CreateReversal(
        InventoryMovement original,
        decimal balanceAfter,
        string performedByUserId,
        string reason)
    {
        if (original is null)
            throw new DomainException("Original movement is required.");
        if (original.MovementType == MovementType.Reversal)
            throw new ConflictException("A reversal movement cannot itself be reversed.");
        if (original.MovementType is MovementType.TransferOut or MovementType.TransferIn)
            throw new ConflictException("Transfer movements cannot be reversed individually; create a compensating transfer instead.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("A reason is required for reversing a movement.");

        return new InventoryMovement(
            original.WarehouseId,
            original.ProductId,
            MovementType.Reversal,
            -original.QuantityDelta,
            balanceAfter,
            performedByUserId,
            "Reversal",
            original.Id,
            original.Id,
            reason);
    }
}
