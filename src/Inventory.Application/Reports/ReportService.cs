using Inventory.Application.Abstractions;
using Inventory.Application.Inventory;
using Inventory.Application.Security;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Reports;

public sealed record WarehouseSummaryDto(
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    int DistinctProductCount,
    decimal TotalUnitsOnHand,
    int LowStockProductCount);

public sealed record InboundOutboundSummaryDto(
    Guid WarehouseId,
    string WarehouseCode,
    decimal TotalInboundQuantity,
    decimal TotalOutboundQuantity,
    decimal NetQuantityDelta,
    int MovementCount);

public interface IReportService
{
    Task<IReadOnlyList<StockBalanceDto>> GetCurrentStockReportAsync(Guid? warehouseId, CancellationToken ct);
    Task<IReadOnlyList<StockBalanceDto>> GetLowStockReportAsync(Guid? warehouseId, CancellationToken ct);
    Task<IReadOnlyList<WarehouseSummaryDto>> GetWarehouseSummaryAsync(CancellationToken ct);
    Task<IReadOnlyList<InboundOutboundSummaryDto>> GetInboundOutboundReportAsync(DateTime? fromUtc, DateTime? toUtc, Guid? warehouseId, CancellationToken ct);
}

public sealed class ReportService : IReportService
{
    private readonly IAppDbContext _db;
    private readonly IInventoryService _inventoryService;
    private readonly IWarehouseAuthorizationService _warehouseAuth;

    public ReportService(IAppDbContext db, IInventoryService inventoryService, IWarehouseAuthorizationService warehouseAuth)
    {
        _db = db;
        _inventoryService = inventoryService;
        _warehouseAuth = warehouseAuth;
    }

    public Task<IReadOnlyList<StockBalanceDto>> GetCurrentStockReportAsync(Guid? warehouseId, CancellationToken ct)
        => _inventoryService.GetStockOverviewAsync(warehouseId, null, lowStockOnly: false, ct);

    public Task<IReadOnlyList<StockBalanceDto>> GetLowStockReportAsync(Guid? warehouseId, CancellationToken ct)
        => _inventoryService.GetStockOverviewAsync(warehouseId, null, lowStockOnly: true, ct);

    public async Task<IReadOnlyList<WarehouseSummaryDto>> GetWarehouseSummaryAsync(CancellationToken ct)
    {
        var accessible = await _warehouseAuth.GetAccessibleWarehouseIdsAsync(ct);

        var warehousesQuery = _db.Warehouses.AsNoTracking().Where(w => w.IsActive);
        if (accessible is not null)
            warehousesQuery = warehousesQuery.Where(w => accessible.Contains(w.Id));

        var warehouses = await warehousesQuery.OrderBy(w => w.Code).ToListAsync(ct);

        var balancesQuery = _db.StockBalances.AsNoTracking().Include(b => b.Product).AsQueryable();
        if (accessible is not null)
            balancesQuery = balancesQuery.Where(b => accessible.Contains(b.WarehouseId));

        var balances = await balancesQuery.ToListAsync(ct);

        var grouped = balances.GroupBy(b => b.WarehouseId).ToDictionary(g => g.Key, g => g.ToList());

        return warehouses.Select(w =>
        {
            var items = grouped.GetValueOrDefault(w.Id, []);
            return new WarehouseSummaryDto(
                w.Id,
                w.Code,
                w.Name,
                items.Count(i => i.OnHandQuantity > 0),
                items.Sum(i => i.OnHandQuantity),
                items.Count(i => i.OnHandQuantity <= i.Product.MinimumStockThreshold));
        }).ToList();
    }

    public async Task<IReadOnlyList<InboundOutboundSummaryDto>> GetInboundOutboundReportAsync(
        DateTime? fromUtc, DateTime? toUtc, Guid? warehouseId, CancellationToken ct)
    {
        var accessible = await _warehouseAuth.GetAccessibleWarehouseIdsAsync(ct);
        if (warehouseId.HasValue && accessible is not null && !accessible.Contains(warehouseId.Value))
            throw new ForbiddenAccessException($"User does not have access to warehouse '{warehouseId.Value}'.");

        var query = _db.InventoryMovements.AsNoTracking()
            .Include(m => m.Warehouse)
            .AsQueryable();

        if (accessible is not null)
            query = query.Where(m => accessible.Contains(m.WarehouseId));
        if (warehouseId.HasValue)
            query = query.Where(m => m.WarehouseId == warehouseId.Value);
        if (fromUtc.HasValue)
            query = query.Where(m => m.OccurredAtUtc >= fromUtc.Value);
        if (toUtc.HasValue)
            query = query.Where(m => m.OccurredAtUtc <= toUtc.Value);

        var movements = await query.ToListAsync(ct);

        return movements
            .GroupBy(m => new { m.WarehouseId, m.Warehouse.Code })
            .OrderBy(g => g.Key.Code)
            .Select(g =>
            {
                var inbound = g.Where(m => m.QuantityDelta > 0).Sum(m => m.QuantityDelta);
                var outbound = g.Where(m => m.QuantityDelta < 0).Sum(m => Math.Abs(m.QuantityDelta));
                return new InboundOutboundSummaryDto(
                    g.Key.WarehouseId,
                    g.Key.Code,
                    inbound,
                    outbound,
                    inbound - outbound,
                    g.Count());
            })
            .ToList();
    }
}
