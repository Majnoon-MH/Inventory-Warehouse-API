using Inventory.Domain.Exceptions;

namespace Inventory.Domain.Entities;

public sealed class UserWarehouseAccess
{
    private UserWarehouseAccess() { }

    public UserWarehouseAccess(string userId, Guid warehouseId, string assignedByUserId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new DomainException("UserId is required.");
        if (warehouseId == Guid.Empty)
            throw new DomainException("WarehouseId is required.");
        if (string.IsNullOrWhiteSpace(assignedByUserId))
            throw new DomainException("AssignedByUserId is required.");

        Id = Guid.NewGuid();
        UserId = userId.Trim();
        WarehouseId = warehouseId;
        AssignedByUserId = assignedByUserId.Trim();
        AssignedAtUtc = DateTime.UtcNow;
    }

    public Guid Id { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public Guid WarehouseId { get; private set; }
    public Warehouse Warehouse { get; private set; } = null!;
    public DateTime AssignedAtUtc { get; private set; }
    public string AssignedByUserId { get; private set; } = string.Empty;
}
