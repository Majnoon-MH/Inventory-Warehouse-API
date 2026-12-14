using FluentValidation;
using Inventory.Application.Abstractions;
using Inventory.Application.Common;
using Inventory.Application.Security;
using Inventory.Domain.Entities;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Inventory;

public sealed record StockInRequest(Guid WarehouseId, Guid ProductId, decimal Quantity, string? Reason);
public sealed record StockOutRequest(Guid WarehouseId, Guid ProductId, decimal Quantity, string? Reason);
public sealed record StockAdjustmentRequest(Guid WarehouseId, Guid ProductId, decimal QuantityDelta, string Reason);
public sealed record ReverseMovementRequest(string Reason);

public sealed record StockBalanceDto(
    Guid Id,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    Guid ProductId,
    string ProductSku,
    string ProductName,
    UnitOfMeasure UnitOfMeasure,
    decimal OnHandQuantity,
    decimal AvailableQuantity,
    decimal MinimumStockThreshold,
    bool IsLowStock,
    DateTime UpdatedAtUtc);

public sealed record InventoryMovementDto(
    Guid Id,
    Guid WarehouseId,
    string WarehouseCode,
    Guid ProductId,
    string ProductSku,
    string ProductName,
    MovementType MovementType,
    decimal QuantityDelta,
    decimal BalanceAfter,
    string? ReferenceType,
    Guid? ReferenceId,
    Guid? ReversedMovementId,
    string? Reason,
    string PerformedByUserId,
    DateTime OccurredAtUtc);

public sealed record MovementQuery(
    Guid? WarehouseId = null,
    Guid? ProductId = null,
    MovementType? MovementType = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    int PageNumber = 1,
    int PageSize = 25);

public sealed record ReconciliationItemDto(
    Guid WarehouseId,
    string WarehouseCode,
    Guid ProductId,
    string ProductSku,
    decimal StoredOnHandQuantity,
    decimal LedgerSumQuantity,
    decimal Discrepancy);

public sealed record ReconciliationReportDto(
    DateTime CheckedAtUtc,
    int TotalPairsChecked,
    int DiscrepancyCount,
    bool IsConsistent,
    IReadOnlyList<ReconciliationItemDto> Discrepancies);

public sealed class StockInValidator : AbstractValidator<StockInRequest>
{
    public StockInValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed class StockOutValidator : AbstractValidator<StockOutRequest>
{
    public StockOutValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed class StockAdjustmentValidator : AbstractValidator<StockAdjustmentRequest>
{
    public StockAdjustmentValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.QuantityDelta).NotEqual(0);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

public sealed class ReverseMovementValidator : AbstractValidator<ReverseMovementRequest>
{
    public ReverseMovementValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

public interface IInventoryService
{
    Task<InventoryMovementDto> StockInAsync(StockInRequest request, CancellationToken ct);
    Task<InventoryMovementDto> StockOutAsync(StockOutRequest request, CancellationToken ct);
    Task<InventoryMovementDto> AdjustStockAsync(StockAdjustmentRequest request, CancellationToken ct);
    Task<InventoryMovementDto> ReverseMovementAsync(Guid movementId, ReverseMovementRequest request, CancellationToken ct);
    Task<IReadOnlyList<StockBalanceDto>> GetStockOverviewAsync(Guid? warehouseId, Guid? productId, bool lowStockOnly, CancellationToken ct);
    Task<PagedResult<InventoryMovementDto>> GetMovementsAsync(MovementQuery query, CancellationToken ct);
    Task<ReconciliationReportDto> ReconcileAsync(Guid? warehouseId, CancellationToken ct);
}

public sealed class InventoryService : IInventoryService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IWarehouseAuthorizationService _warehouseAuth;
    private readonly IValidator<StockInRequest> _stockInValidator;
    private readonly IValidator<StockOutRequest> _stockOutValidator;
    private readonly IValidator<StockAdjustmentRequest> _adjustmentValidator;
    private readonly IValidator<ReverseMovementRequest> _reverseValidator;

    public InventoryService(
        IAppDbContext db,
        ICurrentUserService currentUser,
        IWarehouseAuthorizationService warehouseAuth,
        IValidator<StockInRequest> stockInValidator,
        IValidator<StockOutRequest> stockOutValidator,
        IValidator<StockAdjustmentRequest> adjustmentValidator,
        IValidator<ReverseMovementRequest> reverseValidator)
    {
        _db = db;
        _currentUser = currentUser;
        _warehouseAuth = warehouseAuth;
        _stockInValidator = stockInValidator;
        _stockOutValidator = stockOutValidator;
        _adjustmentValidator = adjustmentValidator;
        _reverseValidator = reverseValidator;
    }

    public async Task<InventoryMovementDto> StockInAsync(StockInRequest request, CancellationToken ct)
    {
        await _stockInValidator.ValidateAndThrowAsync(request, ct);
        return await ExecuteStockMutationAsync(
            request.WarehouseId, request.ProductId, MovementType.StockIn,
            request.Quantity, "Manual", null, request.Reason, ct);
    }

    public async Task<InventoryMovementDto> StockOutAsync(StockOutRequest request, CancellationToken ct)
    {
        await _stockOutValidator.ValidateAndThrowAsync(request, ct);
        return await ExecuteStockMutationAsync(
            request.WarehouseId, request.ProductId, MovementType.StockOut,
            -request.Quantity, "Manual", null, request.Reason, ct);
    }

    public async Task<InventoryMovementDto> AdjustStockAsync(StockAdjustmentRequest request, CancellationToken ct)
    {
        await _adjustmentValidator.ValidateAndThrowAsync(request, ct);
        return await ExecuteStockMutationAsync(
            request.WarehouseId, request.ProductId, MovementType.Adjustment,
            request.QuantityDelta, "Manual", null, request.Reason, ct);
    }

    public async Task<InventoryMovementDto> ReverseMovementAsync(Guid movementId, ReverseMovementRequest request, CancellationToken ct)
    {
        await _reverseValidator.ValidateAndThrowAsync(request, ct);

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var original = await _db.InventoryMovements
                .Include(m => m.Warehouse)
                .Include(m => m.Product)
                .FirstOrDefaultAsync(m => m.Id == movementId, ct)
                ?? throw new NotFoundException(nameof(InventoryMovement), movementId);

            await _warehouseAuth.EnsureCanAccessWarehouseAsync(original.WarehouseId, ct);

            if (original.MovementType == MovementType.Reversal)
                throw new ConflictException("A reversal movement cannot itself be reversed.");

            var alreadyReversed = await _db.InventoryMovements
                .AnyAsync(m => m.ReversedMovementId == movementId, ct);
            if (alreadyReversed)
                throw new ConflictException($"Movement '{movementId}' has already been reversed.");

            var balance = await _db.StockBalances
                .FirstOrDefaultAsync(b => b.WarehouseId == original.WarehouseId && b.ProductId == original.ProductId, ct)
                ?? throw new ConflictException("Stock balance record not found for reversal.");

            var newBalance = balance.ApplyDelta(-original.QuantityDelta);
            var reversal = InventoryMovement.CreateReversal(original, newBalance, _currentUser.UserId, request.Reason);

            _db.InventoryMovements.Add(reversal);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return MapMovementDto(reversal, original.Warehouse.Code, original.Product.Sku, original.Product.Name);
        });
    }

    public async Task<IReadOnlyList<StockBalanceDto>> GetStockOverviewAsync(
        Guid? warehouseId, Guid? productId, bool lowStockOnly, CancellationToken ct)
    {
        var accessible = await _warehouseAuth.GetAccessibleWarehouseIdsAsync(ct);
        if (warehouseId.HasValue && accessible is not null && !accessible.Contains(warehouseId.Value))
            throw new ForbiddenAccessException($"User does not have access to warehouse '{warehouseId.Value}'.");

        var query = _db.StockBalances.AsNoTracking()
            .Include(b => b.Warehouse)
            .Include(b => b.Product)
            .AsQueryable();

        if (accessible is not null)
            query = query.Where(b => accessible.Contains(b.WarehouseId));
        if (warehouseId.HasValue)
            query = query.Where(b => b.WarehouseId == warehouseId.Value);
        if (productId.HasValue)
            query = query.Where(b => b.ProductId == productId.Value);
        if (lowStockOnly)
            query = query.Where(b => b.OnHandQuantity <= b.Product.MinimumStockThreshold);

        return await query
            .OrderBy(b => b.Warehouse.Code)
            .ThenBy(b => b.Product.Sku)
            .Select(b => new StockBalanceDto(
                b.Id,
                b.WarehouseId,
                b.Warehouse.Code,
                b.Warehouse.Name,
                b.ProductId,
                b.Product.Sku,
                b.Product.Name,
                b.Product.UnitOfMeasure,
                b.OnHandQuantity,
                b.OnHandQuantity,
                b.Product.MinimumStockThreshold,
                b.OnHandQuantity <= b.Product.MinimumStockThreshold,
                b.UpdatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<PagedResult<InventoryMovementDto>> GetMovementsAsync(MovementQuery query, CancellationToken ct)
    {
        var accessible = await _warehouseAuth.GetAccessibleWarehouseIdsAsync(ct);
        if (query.WarehouseId.HasValue && accessible is not null && !accessible.Contains(query.WarehouseId.Value))
            throw new ForbiddenAccessException($"User does not have access to warehouse '{query.WarehouseId.Value}'.");

        var pageNumber = Math.Max(1, query.PageNumber);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var movements = _db.InventoryMovements.AsNoTracking()
            .Include(m => m.Warehouse)
            .Include(m => m.Product)
            .AsQueryable();

        if (accessible is not null)
            movements = movements.Where(m => accessible.Contains(m.WarehouseId));
        if (query.WarehouseId.HasValue)
            movements = movements.Where(m => m.WarehouseId == query.WarehouseId.Value);
        if (query.ProductId.HasValue)
            movements = movements.Where(m => m.ProductId == query.ProductId.Value);
        if (query.MovementType.HasValue)
            movements = movements.Where(m => m.MovementType == query.MovementType.Value);
        if (query.FromUtc.HasValue)
            movements = movements.Where(m => m.OccurredAtUtc >= query.FromUtc.Value);
        if (query.ToUtc.HasValue)
            movements = movements.Where(m => m.OccurredAtUtc <= query.ToUtc.Value);

        var totalCount = await movements.CountAsync(ct);
        var items = await movements
            .OrderByDescending(m => m.OccurredAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new InventoryMovementDto(
                m.Id, m.WarehouseId, m.Warehouse.Code, m.ProductId, m.Product.Sku, m.Product.Name,
                m.MovementType, m.QuantityDelta, m.BalanceAfter, m.ReferenceType, m.ReferenceId,
                m.ReversedMovementId, m.Reason, m.PerformedByUserId, m.OccurredAtUtc))
            .ToListAsync(ct);

        return new PagedResult<InventoryMovementDto>(items, pageNumber, pageSize, totalCount);
    }

    public async Task<ReconciliationReportDto> ReconcileAsync(Guid? warehouseId, CancellationToken ct)
    {
        var accessible = await _warehouseAuth.GetAccessibleWarehouseIdsAsync(ct);
        if (warehouseId.HasValue && accessible is not null && !accessible.Contains(warehouseId.Value))
            throw new ForbiddenAccessException($"User does not have access to warehouse '{warehouseId.Value}'.");

        var balancesQuery = _db.StockBalances.AsNoTracking()
            .Include(b => b.Warehouse)
            .Include(b => b.Product)
            .AsQueryable();
        var movementsQuery = _db.InventoryMovements.AsNoTracking().AsQueryable();

        if (accessible is not null)
        {
            balancesQuery = balancesQuery.Where(b => accessible.Contains(b.WarehouseId));
            movementsQuery = movementsQuery.Where(m => accessible.Contains(m.WarehouseId));
        }

        if (warehouseId.HasValue)
        {
            balancesQuery = balancesQuery.Where(b => b.WarehouseId == warehouseId.Value);
            movementsQuery = movementsQuery.Where(m => m.WarehouseId == warehouseId.Value);
        }

        var balances = await balancesQuery.ToListAsync(ct);
        var ledgerSums = await movementsQuery
            .GroupBy(m => new { m.WarehouseId, m.ProductId })
            .Select(g => new { g.Key.WarehouseId, g.Key.ProductId, Sum = g.Sum(x => x.QuantityDelta) })
            .ToListAsync(ct);

        var ledgerLookup = ledgerSums.ToDictionary(x => (x.WarehouseId, x.ProductId), x => x.Sum);
        var discrepancies = new List<ReconciliationItemDto>();

        foreach (var b in balances)
        {
            var ledgerQty = ledgerLookup.GetValueOrDefault((b.WarehouseId, b.ProductId), 0m);
            if (b.OnHandQuantity != ledgerQty)
            {
                discrepancies.Add(new ReconciliationItemDto(
                    b.WarehouseId, b.Warehouse.Code, b.ProductId, b.Product.Sku,
                    b.OnHandQuantity, ledgerQty, b.OnHandQuantity - ledgerQty));
            }
        }

        var balanceKeys = balances.Select(b => (b.WarehouseId, b.ProductId)).ToHashSet();
        foreach (var orphan in ledgerSums.Where(l => !balanceKeys.Contains((l.WarehouseId, l.ProductId)) && l.Sum != 0m))
        {
            discrepancies.Add(new ReconciliationItemDto(
                orphan.WarehouseId, string.Empty, orphan.ProductId, string.Empty,
                0m, orphan.Sum, -orphan.Sum));
        }

        return new ReconciliationReportDto(
            DateTime.UtcNow,
            balances.Count,
            discrepancies.Count,
            discrepancies.Count == 0,
            discrepancies);
    }

    private async Task<InventoryMovementDto> ExecuteStockMutationAsync(
        Guid warehouseId,
        Guid productId,
        MovementType movementType,
        decimal quantityDelta,
        string? referenceType,
        Guid? referenceId,
        string? reason,
        CancellationToken ct)
    {
        await _warehouseAuth.EnsureCanAccessWarehouseAsync(warehouseId, ct);

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var warehouse = await _db.Warehouses.AsNoTracking()
                .FirstOrDefaultAsync(w => w.Id == warehouseId, ct)
                ?? throw new NotFoundException(nameof(Warehouse), warehouseId);
            if (!warehouse.IsActive)
                throw new DomainException($"Warehouse '{warehouse.Code}' is inactive.");

            var product = await _db.Products.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == productId, ct)
                ?? throw new NotFoundException(nameof(Product), productId);
            if (!product.IsActive)
                throw new DomainException($"Product '{product.Sku}' is inactive.");

            var balance = await _db.StockBalances
                .FirstOrDefaultAsync(b => b.WarehouseId == warehouseId && b.ProductId == productId, ct);

            if (balance is null)
            {
                if (quantityDelta < 0m)
                    throw new InsufficientStockException(warehouseId, productId, 0m, Math.Abs(quantityDelta));

                balance = new StockBalance(warehouseId, productId, 0m);
                _db.StockBalances.Add(balance);
            }

            var newBalance = balance.ApplyDelta(quantityDelta);

            var movement = InventoryMovement.Create(
                warehouseId,
                productId,
                movementType,
                quantityDelta,
                newBalance,
                _currentUser.UserId,
                referenceType,
                referenceId,
                reason);

            _db.InventoryMovements.Add(movement);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return MapMovementDto(movement, warehouse.Code, product.Sku, product.Name);
        });
    }

    private static InventoryMovementDto MapMovementDto(
        InventoryMovement m, string warehouseCode, string productSku, string productName) => new(
        m.Id, m.WarehouseId, warehouseCode, m.ProductId, productSku, productName,
        m.MovementType, m.QuantityDelta, m.BalanceAfter, m.ReferenceType, m.ReferenceId,
        m.ReversedMovementId, m.Reason, m.PerformedByUserId, m.OccurredAtUtc);
}
