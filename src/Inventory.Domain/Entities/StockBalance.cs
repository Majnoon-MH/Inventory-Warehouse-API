using Inventory.Domain.Exceptions;

namespace Inventory.Domain.Entities;

public sealed class StockBalance
{
    private StockBalance() { }

    public StockBalance(Guid warehouseId, Guid productId, decimal initialQuantity = 0m)
    {
        if (warehouseId == Guid.Empty)
            throw new DomainException("WarehouseId is required.");
        if (productId == Guid.Empty)
            throw new DomainException("ProductId is required.");
        if (initialQuantity < 0)
            throw new DomainException("Initial stock quantity cannot be negative.");

        Id = Guid.NewGuid();
        WarehouseId = warehouseId;
        ProductId = productId;
        OnHandQuantity = decimal.Round(initialQuantity, 4, MidpointRounding.AwayFromZero);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Warehouse Warehouse { get; private set; } = null!;
    public Guid ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public decimal OnHandQuantity { get; private set; }
    public byte[] RowVersion { get; private set; } = Array.Empty<byte>();
    public DateTime UpdatedAtUtc { get; private set; }

    public decimal AvailableQuantity => OnHandQuantity;

    public decimal ApplyDelta(decimal quantityDelta)
    {
        var normalizedDelta = decimal.Round(quantityDelta, 4, MidpointRounding.AwayFromZero);
        if (normalizedDelta == 0m)
            throw new DomainException("Quantity delta must be non-zero.");

        var nextQuantity = OnHandQuantity + normalizedDelta;
        if (nextQuantity < 0m)
            throw new InsufficientStockException(WarehouseId, ProductId, OnHandQuantity, Math.Abs(normalizedDelta));

        OnHandQuantity = nextQuantity;
        UpdatedAtUtc = DateTime.UtcNow;
        return OnHandQuantity;
    }
}
