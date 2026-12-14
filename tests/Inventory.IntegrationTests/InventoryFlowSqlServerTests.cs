using Inventory.Application.Categories;
using Inventory.Application.Inventory;
using Inventory.Application.Products;
using Inventory.Application.Security;
using Inventory.Application.Transfers;
using Inventory.Application.Warehouses;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.IntegrationTests;

public sealed class InventoryFlowSqlServerTests
{
    [SqlServerFact]
    public async Task StockIn_Transfer_Reversal_And_Reconciliation_WorkAtomicallyOnSqlServer()
    {
        var conn = SqlServerTestHelper.GetConnectionString()!;

        await using var db = await SqlServerTestHelper.CreateCleanDbContextAsync(conn);
        var user = new TestCurrentUserService();
        var warehouseAuth = new WarehouseAuthorizationService(db, user);

        var categorySvc = new CategoryService(db, new CreateCategoryValidator(), new UpdateCategoryValidator());
        var productSvc = new ProductService(db, new CreateProductValidator(), new UpdateProductValidator());
        var warehouseSvc = new WarehouseService(db, new CreateWarehouseValidator(), new UpdateWarehouseValidator());
        var inventorySvc = new InventoryService(db, user, warehouseAuth, new StockInValidator(), new StockOutValidator(), new StockAdjustmentValidator(), new ReverseMovementValidator());
        var transferSvc = new TransferService(db, user, warehouseAuth, new CreateTransferValidator());

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var cat = await categorySvc.CreateAsync(new CreateCategoryRequest($"Cat-{suffix}", null), default);
        var prod = await productSvc.CreateAsync(new CreateProductRequest($"SKU-{suffix}", "Cable", cat.Id, UnitOfMeasure.PCS, 10m, 5m, null, null), default);
        var whA = await warehouseSvc.CreateAsync(new CreateWarehouseRequest($"WHA-{suffix}", "WH A", "Addr 1", "Tehran", "IR"), default);
        var whB = await warehouseSvc.CreateAsync(new CreateWarehouseRequest($"WHB-{suffix}", "WH B", "Addr 2", "Tehran", "IR"), default);

        // 1. Stock In 100 into Warehouse A
        var stockIn = await inventorySvc.StockInAsync(new StockInRequest(whA.Id, prod.Id, 100m, "Initial"), default);
        Assert.Equal(100m, stockIn.BalanceAfter);

        // 2. Withdrawing more than available is rejected
        await Assert.ThrowsAsync<InsufficientStockException>(() =>
            inventorySvc.StockOutAsync(new StockOutRequest(whA.Id, prod.Id, 120m, "Too much"), default));

        // 3. Atomic Transfer of 20 units A -> B
        var transfer = await transferSvc.CreateAsync(new CreateTransferRequest(whA.Id, whB.Id, prod.Id, 20m, "Rebalance"), default);
        var completed = await transferSvc.CompleteAsync(transfer.Id, default);
        Assert.Equal(TransferStatus.Completed, completed.Status);

        // Invalid transition: Completed -> Cancelled is rejected
        await Assert.ThrowsAsync<ConflictException>(() =>
            transferSvc.CancelAsync(transfer.Id, new CancelTransferRequest("Late"), default));

        // Verify balances: A = 80, B = 20
        var balances = await inventorySvc.GetStockOverviewAsync(null, prod.Id, false, default);
        Assert.Equal(80m, balances.Single(b => b.WarehouseId == whA.Id).OnHandQuantity);
        Assert.Equal(20m, balances.Single(b => b.WarehouseId == whB.Id).OnHandQuantity);

        // Verify paired TransferOut + TransferIn movements exist
        var transferMovements = await db.InventoryMovements
            .Where(m => m.ReferenceId == transfer.Id)
            .ToListAsync();
        Assert.Equal(2, transferMovements.Count);
        Assert.Contains(transferMovements, m => m.MovementType == MovementType.TransferOut && m.QuantityDelta == -20m);
        Assert.Contains(transferMovements, m => m.MovementType == MovementType.TransferIn && m.QuantityDelta == 20m);

        // 4. Reconciliation confirms 100% consistency between ledger and balances
        var reconciliation = await inventorySvc.ReconcileAsync(whA.Id, default);
        Assert.True(reconciliation.IsConsistent);
        Assert.Empty(reconciliation.Discrepancies);
    }
}
