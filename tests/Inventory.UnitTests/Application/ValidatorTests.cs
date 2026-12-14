using Inventory.Application.Inventory;
using Inventory.Application.Products;
using Inventory.Application.Transfers;
using Inventory.Application.Warehouses;
using Inventory.Domain.Enums;

namespace Inventory.UnitTests.Application;

public sealed class ValidatorTests
{
    [Fact]
    public void CreateProductValidator_NegativePrice_Fails()
    {
        var validator = new CreateProductValidator();
        var req = new CreateProductRequest("SKU-1", "Item", Guid.NewGuid(), UnitOfMeasure.PCS, -1m, 5m, null, null);

        var result = validator.Validate(req);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateProductRequest.UnitPrice));
    }

    [Fact]
    public void StockOutValidator_NonPositiveQuantity_Fails()
    {
        var validator = new StockOutValidator();
        var req = new StockOutRequest(Guid.NewGuid(), Guid.NewGuid(), 0m, "test");

        var result = validator.Validate(req);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void StockAdjustmentValidator_MissingReason_Fails()
    {
        var validator = new StockAdjustmentValidator();
        var req = new StockAdjustmentRequest(Guid.NewGuid(), Guid.NewGuid(), -5m, "");

        var result = validator.Validate(req);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(StockAdjustmentRequest.Reason));
    }

    [Fact]
    public void StockAdjustmentValidator_ZeroDelta_Fails()
    {
        var validator = new StockAdjustmentValidator();
        var req = new StockAdjustmentRequest(Guid.NewGuid(), Guid.NewGuid(), 0m, "cycle count");

        var result = validator.Validate(req);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void CreateTransferValidator_SameWarehouses_Fails()
    {
        var validator = new CreateTransferValidator();
        var whId = Guid.NewGuid();
        var req = new CreateTransferRequest(whId, whId, Guid.NewGuid(), 10m, null);

        var result = validator.Validate(req);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void CreateWarehouseValidator_EmptyCode_Fails()
    {
        var validator = new CreateWarehouseValidator();
        var req = new CreateWarehouseRequest("", "Main", "123 St", "Tehran", "Iran");

        var result = validator.Validate(req);

        Assert.False(result.IsValid);
    }
}
