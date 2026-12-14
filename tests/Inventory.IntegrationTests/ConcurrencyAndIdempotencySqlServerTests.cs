using Inventory.Application.Categories;
using Inventory.Application.Idempotency;
using Inventory.Application.Inventory;
using Inventory.Application.Products;
using Inventory.Application.Security;
using Inventory.Application.Warehouses;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.IntegrationTests;

public sealed class ConcurrencyAndIdempotencySqlServerTests
{
    [SqlServerFact]
    public async Task ConcurrentWithdrawals_80And50From100_NeverProduceNegativeStock()
    {
        var conn = SqlServerTestHelper.GetConnectionString()!;

        // Setup seed data
        Guid whId, prodId;
        await using (var setupDb = await SqlServerTestHelper.CreateCleanDbContextAsync(conn))
        {
            var admin = new TestCurrentUserService();
            var auth = new WarehouseAuthorizationService(setupDb, admin);
            var catSvc = new CategoryService(setupDb, new CreateCategoryValidator(), new UpdateCategoryValidator());
            var prodSvc = new ProductService(setupDb, new CreateProductValidator(), new UpdateProductValidator());
            var whSvc = new WarehouseService(setupDb, new CreateWarehouseValidator(), new UpdateWarehouseValidator());
            var invSvc = new InventoryService(setupDb, admin, auth, new StockInValidator(), new StockOutValidator(), new StockAdjustmentValidator(), new ReverseMovementValidator());

            var suffix = Guid.NewGuid().ToString("N")[..6];
            var cat = await catSvc.CreateAsync(new CreateCategoryRequest($"ConcCat-{suffix}", null), default);
            var prod = await prodSvc.CreateAsync(new CreateProductRequest($"CSKU-{suffix}", "Bolt", cat.Id, UnitOfMeasure.PCS, 5m, 1m, null, null), default);
            var wh = await whSvc.CreateAsync(new CreateWarehouseRequest($"CWH-{suffix}", "Conc WH", "Addr", "Tehran", "IR"), default);
            await invSvc.StockInAsync(new StockInRequest(wh.Id, prod.Id, 100m, "Seed 100"), default);
            whId = wh.Id;
            prodId = prod.Id;
        }

        // Execute 80 and 50 withdrawals concurrently on separate DbContexts
        var barrier = new TaskCompletionSource();
        Task<bool> RunWithdrawal(decimal qty) => Task.Run(async () =>
        {
            await using var db = await SqlServerTestHelper.CreateCleanDbContextAsync(conn);
            var admin = new TestCurrentUserService();
            var auth = new WarehouseAuthorizationService(db, admin);
            var invSvc = new InventoryService(db, admin, auth, new StockInValidator(), new StockOutValidator(), new StockAdjustmentValidator(), new ReverseMovementValidator());

            await barrier.Task;
            try
            {
                await invSvc.StockOutAsync(new StockOutRequest(whId, prodId, qty, $"Concurrent {qty}"), default);
                return true;
            }
            catch (Exception ex) when (ex is InsufficientStockException or DbUpdateConcurrencyException or ConflictException)
            {
                return false;
            }
        });

        var t1 = RunWithdrawal(80m);
        var t2 = RunWithdrawal(50m);
        barrier.SetResult();
        var results = await Task.WhenAll(t1, t2);

        // At most one withdrawal can succeed!
        Assert.Equal(1, results.Count(r => r));

        await using var verifyDb = await SqlServerTestHelper.CreateCleanDbContextAsync(conn);
        var finalBalance = await verifyDb.StockBalances.SingleAsync(b => b.WarehouseId == whId && b.ProductId == prodId);
        Assert.True(finalBalance.OnHandQuantity is 20m or 50m, $"Unexpected final balance: {finalBalance.OnHandQuantity}");
    }

    [SqlServerFact]
    public async Task Idempotency_DuplicateRequest_ReplaysResponseWithoutDuplicateMovement()
    {
        var conn = SqlServerTestHelper.GetConnectionString()!;
        await using var db = await SqlServerTestHelper.CreateCleanDbContextAsync(conn);

        var admin = new TestCurrentUserService();
        var auth = new WarehouseAuthorizationService(db, admin);
        var idempotency = new IdempotencyService(db, admin);
        var catSvc = new CategoryService(db, new CreateCategoryValidator(), new UpdateCategoryValidator());
        var prodSvc = new ProductService(db, new CreateProductValidator(), new UpdateProductValidator());
        var whSvc = new WarehouseService(db, new CreateWarehouseValidator(), new UpdateWarehouseValidator());
        var invSvc = new InventoryService(db, admin, auth, new StockInValidator(), new StockOutValidator(), new StockAdjustmentValidator(), new ReverseMovementValidator());

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var cat = await catSvc.CreateAsync(new CreateCategoryRequest($"IdemCat-{suffix}", null), default);
        var prod = await prodSvc.CreateAsync(new CreateProductRequest($"ISKU-{suffix}", "Nut", cat.Id, UnitOfMeasure.PCS, 2m, 1m, null, null), default);
        var wh = await whSvc.CreateAsync(new CreateWarehouseRequest($"IWH-{suffix}", "Idem WH", "Addr", "Tehran", "IR"), default);

        var req = new StockInRequest(wh.Id, prod.Id, 25m, "Receipt");
        var key = $"idem-{suffix}";

        var first = await idempotency.ExecuteAsync(key, "POST:/api/inventory/stock-in", req, () => invSvc.StockInAsync(req, default), default);
        var second = await idempotency.ExecuteAsync(key, "POST:/api/inventory/stock-in", req, () => invSvc.StockInAsync(req, default), default);

        Assert.Equal(first.Id, second.Id);
        var count = await db.InventoryMovements.CountAsync(m => m.WarehouseId == wh.Id && m.ProductId == prod.Id);
        Assert.Equal(1, count);

        // Same key with different payload -> 409 ConflictException
        var differentReq = new StockInRequest(wh.Id, prod.Id, 99m, "Tampered");
        await Assert.ThrowsAsync<ConflictException>(() =>
            idempotency.ExecuteAsync(key, "POST:/api/inventory/stock-in", differentReq, () => invSvc.StockInAsync(differentReq, default), default));
    }

    [SqlServerFact]
    public async Task WarehouseResourceBoundary_ManagerAssignedToA_CannotModifyWarehouseB()
    {
        var conn = SqlServerTestHelper.GetConnectionString()!;
        await using var db = await SqlServerTestHelper.CreateCleanDbContextAsync(conn);

        var admin = new TestCurrentUserService { UserId = "admin-1" };
        var adminAuth = new WarehouseAuthorizationService(db, admin);
        var catSvc = new CategoryService(db, new CreateCategoryValidator(), new UpdateCategoryValidator());
        var prodSvc = new ProductService(db, new CreateProductValidator(), new UpdateProductValidator());
        var whSvc = new WarehouseService(db, new CreateWarehouseValidator(), new UpdateWarehouseValidator());

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var cat = await catSvc.CreateAsync(new CreateCategoryRequest($"SecCat-{suffix}", null), default);
        var prod = await prodSvc.CreateAsync(new CreateProductRequest($"SSKU-{suffix}", "Lock", cat.Id, UnitOfMeasure.PCS, 15m, 1m, null, null), default);
        var whA = await whSvc.CreateAsync(new CreateWarehouseRequest($"SWA-{suffix}", "WH A", "Addr", "Tehran", "IR"), default);
        var whB = await whSvc.CreateAsync(new CreateWarehouseRequest($"SWB-{suffix}", "WH B", "Addr", "Tehran", "IR"), default);

        await adminAuth.GrantAccessAsync(new AssignWarehouseAccessRequest("manager-a", whA.Id), default);

        var managerUser = new TestCurrentUserService { UserId = "manager-a" };
        managerUser.Roles.Clear();
        managerUser.Roles.Add(Roles.WarehouseManager);
        var managerAuth = new WarehouseAuthorizationService(db, managerUser);
        var managerInvSvc = new InventoryService(db, managerUser, managerAuth, new StockInValidator(), new StockOutValidator(), new StockAdjustmentValidator(), new ReverseMovementValidator());

        // Allowed on Warehouse A
        var ok = await managerInvSvc.StockInAsync(new StockInRequest(whA.Id, prod.Id, 10m, "OK"), default);
        Assert.Equal(10m, ok.BalanceAfter);

        // Forbidden on Warehouse B
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            managerInvSvc.StockInAsync(new StockInRequest(whB.Id, prod.Id, 10m, "IDOR attempt"), default));
    }
}
