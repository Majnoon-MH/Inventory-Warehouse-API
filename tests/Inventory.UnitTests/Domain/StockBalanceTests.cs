using Inventory.Domain.Entities;
using Inventory.Domain.Exceptions;

namespace Inventory.UnitTests.Domain;

public sealed class StockBalanceTests
{
    private readonly Guid _warehouseId = Guid.NewGuid();
    private readonly Guid _productId = Guid.NewGuid();

    [Fact]
    public void ApplyDelta_PositiveQuantity_IncreasesOnHandAndAvailableStock()
    {
        var balance = new StockBalance(_warehouseId, _productId, 10m);

        var updated = balance.ApplyDelta(25.5m);

        Assert.Equal(35.5m, updated);
        Assert.Equal(35.5m, balance.OnHandQuantity);
        Assert.Equal(35.5m, balance.AvailableQuantity);
    }

    [Fact]
    public void ApplyDelta_ExactDepletion_AllowsZeroStock()
    {
        var balance = new StockBalance(_warehouseId, _productId, 100m);

        var updated = balance.ApplyDelta(-100m);

        Assert.Equal(0m, updated);
        Assert.Equal(0m, balance.OnHandQuantity);
    }

    [Fact]
    public void ApplyDelta_WithdrawalExceedingOnHand_ThrowsInsufficientStockException()
    {
        var balance = new StockBalance(_warehouseId, _productId, 100m);

        var ex = Assert.Throws<InsufficientStockException>(() => balance.ApplyDelta(-100.0001m));

        Assert.Equal(100m, ex.Available);
        Assert.Equal(100.0001m, ex.Requested);
        Assert.Equal(100m, balance.OnHandQuantity);
    }

    [Fact]
    public void ApplyDelta_ZeroDelta_ThrowsDomainException()
    {
        var balance = new StockBalance(_warehouseId, _productId, 50m);

        Assert.Throws<DomainException>(() => balance.ApplyDelta(0m));
    }

    [Fact]
    public void Constructor_NegativeInitialQuantity_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => new StockBalance(_warehouseId, _productId, -1m));
    }
}
