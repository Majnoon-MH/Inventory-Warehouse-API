namespace Inventory.Domain.Exceptions;

public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}

public sealed class NotFoundException : DomainException
{
    public NotFoundException(string entityName, object key)
        : base($"{entityName} with identifier '{key}' was not found.") { }
}

public sealed class ConflictException : DomainException
{
    public ConflictException(string message) : base(message) { }
}

public sealed class InsufficientStockException : DomainException
{
    public InsufficientStockException(Guid warehouseId, Guid productId, decimal available, decimal requested)
        : base($"Insufficient stock for product '{productId}' in warehouse '{warehouseId}'. Available: {available}, Requested: {requested}.")
    {
        WarehouseId = warehouseId;
        ProductId = productId;
        Available = available;
        Requested = requested;
    }

    public Guid WarehouseId { get; }
    public Guid ProductId { get; }
    public decimal Available { get; }
    public decimal Requested { get; }
}

public sealed class ForbiddenAccessException : DomainException
{
    public ForbiddenAccessException(string message) : base(message) { }
}
