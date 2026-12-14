using Inventory.Application.Abstractions;
using Inventory.Domain.Entities;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Security;

public sealed record WarehouseAccessDto(Guid Id, string UserId, Guid WarehouseId, string WarehouseCode, DateTime AssignedAtUtc, string AssignedByUserId);
public sealed record AssignWarehouseAccessRequest(string UserId, Guid WarehouseId);

public interface IWarehouseAuthorizationService
{
    Task EnsureCanAccessWarehouseAsync(Guid warehouseId, CancellationToken ct);
    Task<HashSet<Guid>?> GetAccessibleWarehouseIdsAsync(CancellationToken ct);
    Task<IReadOnlyList<WarehouseAccessDto>> GetAssignmentsAsync(string? userId, Guid? warehouseId, CancellationToken ct);
    Task<WarehouseAccessDto> GrantAccessAsync(AssignWarehouseAccessRequest request, CancellationToken ct);
    Task RevokeAccessAsync(string userId, Guid warehouseId, CancellationToken ct);
}

public sealed class WarehouseAuthorizationService : IWarehouseAuthorizationService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public WarehouseAuthorizationService(IAppDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task EnsureCanAccessWarehouseAsync(Guid warehouseId, CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
            throw new ForbiddenAccessException("Authentication is required.");

        if (_currentUser.IsInRole(Roles.Administrator))
            return;

        var hasAccess = await _db.UserWarehouseAccesses.AsNoTracking()
            .AnyAsync(a => a.UserId == _currentUser.UserId && a.WarehouseId == warehouseId, ct);

        if (!hasAccess)
            throw new ForbiddenAccessException($"User does not have access to warehouse '{warehouseId}'.");
    }

    public async Task<HashSet<Guid>?> GetAccessibleWarehouseIdsAsync(CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
            throw new ForbiddenAccessException("Authentication is required.");

        if (_currentUser.IsInRole(Roles.Administrator))
            return null; // Unrestricted

        var ids = await _db.UserWarehouseAccesses.AsNoTracking()
            .Where(a => a.UserId == _currentUser.UserId)
            .Select(a => a.WarehouseId)
            .ToListAsync(ct);

        return ids.ToHashSet();
    }

    public async Task<IReadOnlyList<WarehouseAccessDto>> GetAssignmentsAsync(string? userId, Guid? warehouseId, CancellationToken ct)
    {
        var query = _db.UserWarehouseAccesses.AsNoTracking()
            .Include(a => a.Warehouse)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(userId))
            query = query.Where(a => a.UserId == userId.Trim());
        if (warehouseId.HasValue)
            query = query.Where(a => a.WarehouseId == warehouseId.Value);

        return await query
            .OrderBy(a => a.UserId)
            .ThenBy(a => a.Warehouse.Code)
            .Select(a => new WarehouseAccessDto(a.Id, a.UserId, a.WarehouseId, a.Warehouse.Code, a.AssignedAtUtc, a.AssignedByUserId))
            .ToListAsync(ct);
    }

    public async Task<WarehouseAccessDto> GrantAccessAsync(AssignWarehouseAccessRequest request, CancellationToken ct)
    {
        var warehouse = await _db.Warehouses.AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == request.WarehouseId, ct)
            ?? throw new NotFoundException(nameof(Warehouse), request.WarehouseId);

        var normalizedUser = request.UserId.Trim();
        var exists = await _db.UserWarehouseAccesses
            .AnyAsync(a => a.UserId == normalizedUser && a.WarehouseId == request.WarehouseId, ct);
        if (exists)
            throw new ConflictException($"User '{normalizedUser}' already has access to warehouse '{warehouse.Code}'.");

        var entity = new UserWarehouseAccess(normalizedUser, request.WarehouseId, _currentUser.UserId);
        _db.UserWarehouseAccesses.Add(entity);
        await _db.SaveChangesAsync(ct);

        return new WarehouseAccessDto(entity.Id, entity.UserId, entity.WarehouseId, warehouse.Code, entity.AssignedAtUtc, entity.AssignedByUserId);
    }

    public async Task RevokeAccessAsync(string userId, Guid warehouseId, CancellationToken ct)
    {
        var entity = await _db.UserWarehouseAccesses
            .FirstOrDefaultAsync(a => a.UserId == userId.Trim() && a.WarehouseId == warehouseId, ct)
            ?? throw new NotFoundException(nameof(UserWarehouseAccess), $"{userId}:{warehouseId}");

        _db.UserWarehouseAccesses.Remove(entity);
        await _db.SaveChangesAsync(ct);
    }
}
