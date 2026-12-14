using Inventory.Domain.Entities;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;

namespace Inventory.UnitTests.Domain;

public sealed class WarehouseTransferTests
{
    private readonly Guid _sourceId = Guid.NewGuid();
    private readonly Guid _destId = Guid.NewGuid();
    private readonly Guid _productId = Guid.NewGuid();

    [Fact]
    public void Constructor_ValidInputs_CreatesPendingTransfer()
    {
        var transfer = new WarehouseTransfer("tr-001", _sourceId, _destId, _productId, 20m, "user-1");

        Assert.Equal("TR-001", transfer.TransferNumber);
        Assert.Equal(TransferStatus.Pending, transfer.Status);
        Assert.Equal(20m, transfer.Quantity);
    }

    [Fact]
    public void Constructor_SameSourceAndDestination_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() =>
            new WarehouseTransfer("TR-002", _sourceId, _sourceId, _productId, 10m, "user-1"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Constructor_NonPositiveQuantity_ThrowsDomainException(decimal qty)
    {
        Assert.Throws<DomainException>(() =>
            new WarehouseTransfer("TR-003", _sourceId, _destId, _productId, qty, "user-1"));
    }

    [Fact]
    public void Complete_FromPending_TransitionsToCompleted()
    {
        var transfer = new WarehouseTransfer("TR-004", _sourceId, _destId, _productId, 15m, "user-1");

        transfer.Complete("manager-1");

        Assert.Equal(TransferStatus.Completed, transfer.Status);
        Assert.Equal("manager-1", transfer.CompletedByUserId);
        Assert.NotNull(transfer.CompletedAtUtc);
    }

    [Fact]
    public void Complete_AlreadyCompleted_ThrowsConflictException()
    {
        var transfer = new WarehouseTransfer("TR-005", _sourceId, _destId, _productId, 15m, "user-1");
        transfer.Complete("manager-1");

        Assert.Throws<ConflictException>(() => transfer.Complete("manager-2"));
    }

    [Fact]
    public void Cancel_AlreadyCompleted_ThrowsConflictException()
    {
        var transfer = new WarehouseTransfer("TR-006", _sourceId, _destId, _productId, 15m, "user-1");
        transfer.Complete("manager-1");

        Assert.Throws<ConflictException>(() => transfer.Cancel("manager-2", "too late"));
    }

    [Fact]
    public void Complete_AlreadyCancelled_ThrowsConflictException()
    {
        var transfer = new WarehouseTransfer("TR-007", _sourceId, _destId, _productId, 15m, "user-1");
        transfer.Cancel("manager-1", "duplicate");

        Assert.Throws<ConflictException>(() => transfer.Complete("manager-2"));
    }
}
