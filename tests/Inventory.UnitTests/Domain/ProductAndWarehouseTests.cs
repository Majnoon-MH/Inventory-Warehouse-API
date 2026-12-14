using Inventory.Domain.Entities;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;

namespace Inventory.UnitTests.Domain;

public sealed class ProductAndWarehouseTests
{
    [Fact]
    public void Product_NormalizesSkuToUpperCase_AndRoundsDecimals()
    {
        var product = new Product("  sku-abc  ", "Widget", Guid.NewGuid(), UnitOfMeasure.PCS, 12.345m, 1.23456m);

        Assert.Equal("SKU-ABC", product.Sku);
        Assert.Equal(12.35m, product.UnitPrice);
        Assert.Equal(1.2346m, product.MinimumStockThreshold);
        Assert.True(product.IsActive);
    }

    [Fact]
    public void Product_NegativeUnitPrice_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() =>
            new Product("SKU-1", "Widget", Guid.NewGuid(), UnitOfMeasure.PCS, -0.01m, 0m));
    }

    [Fact]
    public void Warehouse_NormalizesCodeToUpperCase_AndSupportsDeactivation()
    {
        var warehouse = new Warehouse(" wh-01 ", "Central", "1 Main St", "Tehran", "Iran");

        Assert.Equal("WH-01", warehouse.Code);
        Assert.True(warehouse.IsActive);

        warehouse.Deactivate();
        Assert.False(warehouse.IsActive);

        warehouse.Activate();
        Assert.True(warehouse.IsActive);
    }
}
