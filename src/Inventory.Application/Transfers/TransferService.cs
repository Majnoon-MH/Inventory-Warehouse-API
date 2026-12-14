using FluentValidation;
using Inventory.Application.Abstractions;
using Inventory.Application.Security;
using Inventory.Domain.Entities;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Transfers;

public sealed record CreateTransferRequest(
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    Guid ProductId,
    decimal Quantity,
    string? Notes);

public sealed record CancelTransferRequest(string? Reason);

public sealed record TransferDto(
    Guid Id,
    string TransferNumber,
    Guid SourceWarehouseId,
    string SourceWarehouseCode,
    Guid DestinationWarehouseId,
    string DestinationWarehouseCode,
    Guid ProductId,
    string ProductSku,
    string ProductName,
    decimal Quantity,
    TransferStatus Status,
    string? Notes,
    string RequestedByUserId,
    string? CompletedByUserId,
    string? CancelledByUserId,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc,
    DateTime? CancelledAtUtc);

public sealed class CreateTransferValidator : AbstractValidator<CreateTransferRequest>
{
    public CreateTransferValidator()
    {
        RuleFor(x => x.SourceWarehouseId).NotEmpty();
        RuleFor(x => x.DestinationWarehouseId).NotEmpty()
            .NotEqual(x => x.SourceWarehouseId).WithMessage("Source and destination warehouses must be different.");
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public interface ITransferService
{
    Task<IReadOnlyList<TransferDto>> GetAllAsync(TransferStatus? status, Guid? warehouseId, CancellationToken ct);
    Task<TransferDto> GetByIdAsync(Guid id, CancellationToken ct);
    Task<TransferDto> CreateAsync(CreateTransferRequest request, CancellationToken ct);
    Task<TransferDto> CompleteAsync(Guid id, CancellationToken ct);
    Task<TransferDto> CancelAsync(Guid id, CancelTransferRequest? request, CancellationToken ct);
}

public sealed class TransferService : ITransferService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IWarehouseAuthorizationService _warehouseAuth;
    private readonly IValidator<CreateTransferRequest> _createValidator;

    public TransferService(
        IAppDbContext db,
        ICurrentUserService currentUser,
        IWarehouseAuthorizationService warehouseAuth,
        IValidator<CreateTransferRequest> createValidator)
    {
        _db = db;
        _currentUser = currentUser;
        _warehouseAuth = warehouseAuth;
        _createValidator = createValidator;
    }

    public async Task<IReadOnlyList<TransferDto>> GetAllAsync(TransferStatus? status, Guid? warehouseId, CancellationToken ct)
    {
        var accessible = await _warehouseAuth.GetAccessibleWarehouseIdsAsync(ct);
        if (warehouseId.HasValue && accessible is not null && !accessible.Contains(warehouseId.Value))
            throw new ForbiddenAccessException($"User does not have access to warehouse '{warehouseId.Value}'.");

        var query = _db.WarehouseTransfers.AsNoTracking()
            .Include(t => t.SourceWarehouse)
            .Include(t => t.DestinationWarehouse)
            .Include(t => t.Product)
            .AsQueryable();

        if (accessible is not null)
            query = query.Where(t => accessible.Contains(t.SourceWarehouseId) || accessible.Contains(t.DestinationWarehouseId));

        if (status.HasValue)
            query = query.Where(t => t.Status == status.Value);
        if (warehouseId.HasValue)
            query = query.Where(t => t.SourceWarehouseId == warehouseId.Value || t.DestinationWarehouseId == warehouseId.Value);

        return await query
            .OrderByDescending(t => t.CreatedAtUtc)
            .Select(t => MapToDto(t))
            .ToListAsync(ct);
    }

    public async Task<TransferDto> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var transfer = await _db.WarehouseTransfers.AsNoTracking()
            .Include(t => t.SourceWarehouse)
            .Include(t => t.DestinationWarehouse)
            .Include(t => t.Product)
            .FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException(nameof(WarehouseTransfer), id);

        var accessible = await _warehouseAuth.GetAccessibleWarehouseIdsAsync(ct);
        if (accessible is not null && !accessible.Contains(transfer.SourceWarehouseId) && !accessible.Contains(transfer.DestinationWarehouseId))
            throw new ForbiddenAccessException($"User does not have access to transfer '{transfer.TransferNumber}'.");

        return MapToDto(transfer);
    }

    public async Task<TransferDto> CreateAsync(CreateTransferRequest request, CancellationToken ct)
    {
        await _createValidator.ValidateAndThrowAsync(request, ct);
        await _warehouseAuth.EnsureCanAccessWarehouseAsync(request.SourceWarehouseId, ct);

        var source = await _db.Warehouses.AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == request.SourceWarehouseId, ct)
            ?? throw new NotFoundException(nameof(Warehouse), request.SourceWarehouseId);
        if (!source.IsActive)
            throw new DomainException($"Source warehouse '{source.Code}' is inactive.");

        var dest = await _db.Warehouses.AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == request.DestinationWarehouseId, ct)
            ?? throw new NotFoundException(nameof(Warehouse), request.DestinationWarehouseId);
        if (!dest.IsActive)
            throw new DomainException($"Destination warehouse '{dest.Code}' is inactive.");

        var product = await _db.Products.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.ProductId, ct)
            ?? throw new NotFoundException(nameof(Product), request.ProductId);
        if (!product.IsActive)
            throw new DomainException($"Product '{product.Sku}' is inactive.");

        var transferNumber = $"TRF-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";

        var transfer = new WarehouseTransfer(
            transferNumber,
            source.Id,
            dest.Id,
            product.Id,
            request.Quantity,
            _currentUser.UserId,
            request.Notes);

        _db.WarehouseTransfers.Add(transfer);
        await _db.SaveChangesAsync(ct);

        return new TransferDto(
            transfer.Id, transfer.TransferNumber,
            source.Id, source.Code, dest.Id, dest.Code,
            product.Id, product.Sku, product.Name,
            transfer.Quantity, transfer.Status, transfer.Notes,
            transfer.RequestedByUserId, transfer.CompletedByUserId, transfer.CancelledByUserId,
            transfer.CreatedAtUtc, transfer.CompletedAtUtc, transfer.CancelledAtUtc);
    }

    public async Task<TransferDto> CompleteAsync(Guid id, CancellationToken ct)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var transfer = await _db.WarehouseTransfers
                .Include(t => t.SourceWarehouse)
                .Include(t => t.DestinationWarehouse)
                .Include(t => t.Product)
                .FirstOrDefaultAsync(t => t.Id == id, ct)
                ?? throw new NotFoundException(nameof(WarehouseTransfer), id);

            await _warehouseAuth.EnsureCanAccessWarehouseAsync(transfer.SourceWarehouseId, ct);

            if (transfer.Status != TransferStatus.Pending)
                throw new ConflictException($"Transfer '{transfer.TransferNumber}' cannot be completed from status '{transfer.Status}'.");

            if (!transfer.SourceWarehouse.IsActive || !transfer.DestinationWarehouse.IsActive || !transfer.Product.IsActive)
                throw new DomainException("Source warehouse, destination warehouse, and product must all be active to complete a transfer.");

            var sourceBalance = await _db.StockBalances
                .FirstOrDefaultAsync(b => b.WarehouseId == transfer.SourceWarehouseId && b.ProductId == transfer.ProductId, ct);

            if (sourceBalance is null)
                throw new InsufficientStockException(transfer.SourceWarehouseId, transfer.ProductId, 0m, transfer.Quantity);

            var sourceAfter = sourceBalance.ApplyDelta(-transfer.Quantity);

            var destBalance = await _db.StockBalances
                .FirstOrDefaultAsync(b => b.WarehouseId == transfer.DestinationWarehouseId && b.ProductId == transfer.ProductId, ct);

            if (destBalance is null)
            {
                destBalance = new StockBalance(transfer.DestinationWarehouseId, transfer.ProductId, 0m);
                _db.StockBalances.Add(destBalance);
            }

            var destAfter = destBalance.ApplyDelta(transfer.Quantity);

            var outbound = InventoryMovement.Create(
                transfer.SourceWarehouseId,
                transfer.ProductId,
                MovementType.TransferOut,
                -transfer.Quantity,
                sourceAfter,
                _currentUser.UserId,
                "Transfer",
                transfer.Id,
                $"Transfer {transfer.TransferNumber} to {transfer.DestinationWarehouse.Code}");

            var inbound = InventoryMovement.Create(
                transfer.DestinationWarehouseId,
                transfer.ProductId,
                MovementType.TransferIn,
                transfer.Quantity,
                destAfter,
                _currentUser.UserId,
                "Transfer",
                transfer.Id,
                $"Transfer {transfer.TransferNumber} from {transfer.SourceWarehouse.Code}");

            _db.InventoryMovements.Add(outbound);
            _db.InventoryMovements.Add(inbound);

            transfer.Complete(_currentUser.UserId);

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return MapToDto(transfer);
        });
    }

    public async Task<TransferDto> CancelAsync(Guid id, CancelTransferRequest? request, CancellationToken ct)
    {
        var transfer = await _db.WarehouseTransfers
            .Include(t => t.SourceWarehouse)
            .Include(t => t.DestinationWarehouse)
            .Include(t => t.Product)
            .FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException(nameof(WarehouseTransfer), id);

        await _warehouseAuth.EnsureCanAccessWarehouseAsync(transfer.SourceWarehouseId, ct);

        transfer.Cancel(_currentUser.UserId, request?.Reason);
        await _db.SaveChangesAsync(ct);

        return MapToDto(transfer);
    }

    private static TransferDto MapToDto(WarehouseTransfer t) => new(
        t.Id, t.TransferNumber,
        t.SourceWarehouseId, t.SourceWarehouse.Code,
        t.DestinationWarehouseId, t.DestinationWarehouse.Code,
        t.ProductId, t.Product.Sku, t.Product.Name,
        t.Quantity, t.Status, t.Notes,
        t.RequestedByUserId, t.CompletedByUserId, t.CancelledByUserId,
        t.CreatedAtUtc, t.CompletedAtUtc, t.CancelledAtUtc);
}
