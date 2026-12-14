using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;

namespace Inventory.Domain.Entities;

public sealed class WarehouseTransfer
{
    private WarehouseTransfer() { }

    public WarehouseTransfer(
        string transferNumber,
        Guid sourceWarehouseId,
        Guid destinationWarehouseId,
        Guid productId,
        decimal quantity,
        string requestedByUserId,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(transferNumber))
            throw new DomainException("TransferNumber is required.");
        if (sourceWarehouseId == Guid.Empty)
            throw new DomainException("SourceWarehouseId is required.");
        if (destinationWarehouseId == Guid.Empty)
            throw new DomainException("DestinationWarehouseId is required.");
        if (sourceWarehouseId == destinationWarehouseId)
            throw new DomainException("Source and destination warehouses must be different.");
        if (productId == Guid.Empty)
            throw new DomainException("ProductId is required.");

        var normalizedQty = decimal.Round(quantity, 4, MidpointRounding.AwayFromZero);
        if (normalizedQty <= 0m)
            throw new DomainException("Transfer quantity must be greater than zero.");
        if (string.IsNullOrWhiteSpace(requestedByUserId))
            throw new DomainException("RequestedByUserId is required.");

        Id = Guid.NewGuid();
        TransferNumber = transferNumber.Trim().ToUpperInvariant();
        SourceWarehouseId = sourceWarehouseId;
        DestinationWarehouseId = destinationWarehouseId;
        ProductId = productId;
        Quantity = normalizedQty;
        Status = TransferStatus.Pending;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        RequestedByUserId = requestedByUserId.Trim();
        CreatedAtUtc = DateTime.UtcNow;
    }

    public Guid Id { get; private set; }
    public string TransferNumber { get; private set; } = string.Empty;
    public Guid SourceWarehouseId { get; private set; }
    public Warehouse SourceWarehouse { get; private set; } = null!;
    public Guid DestinationWarehouseId { get; private set; }
    public Warehouse DestinationWarehouse { get; private set; } = null!;
    public Guid ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public decimal Quantity { get; private set; }
    public TransferStatus Status { get; private set; }
    public string? Notes { get; private set; }
    public string RequestedByUserId { get; private set; } = string.Empty;
    public string? CompletedByUserId { get; private set; }
    public string? CancelledByUserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public DateTime? CancelledAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = Array.Empty<byte>();

    public void Complete(string completedByUserId)
    {
        if (Status != TransferStatus.Pending)
            throw new ConflictException($"Cannot complete transfer '{TransferNumber}' because its current status is '{Status}'.");
        if (string.IsNullOrWhiteSpace(completedByUserId))
            throw new DomainException("CompletedByUserId is required.");

        Status = TransferStatus.Completed;
        CompletedByUserId = completedByUserId.Trim();
        CompletedAtUtc = DateTime.UtcNow;
    }

    public void Cancel(string cancelledByUserId, string? cancellationNotes = null)
    {
        if (Status != TransferStatus.Pending)
            throw new ConflictException($"Cannot cancel transfer '{TransferNumber}' because its current status is '{Status}'.");
        if (string.IsNullOrWhiteSpace(cancelledByUserId))
            throw new DomainException("CancelledByUserId is required.");

        Status = TransferStatus.Cancelled;
        CancelledByUserId = cancelledByUserId.Trim();
        CancelledAtUtc = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(cancellationNotes))
            Notes = string.IsNullOrWhiteSpace(Notes) ? cancellationNotes.Trim() : $"{Notes} | Cancelled: {cancellationNotes.Trim()}";
    }
}
