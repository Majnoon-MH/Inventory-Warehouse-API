using FluentValidation;
using Inventory.Application.Abstractions;
using Inventory.Domain.Entities;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Warehouses;

public sealed record WarehouseDto(
    Guid Id,
    string Code,
    string Name,
    string AddressLine1,
    string City,
    string Country,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record CreateWarehouseRequest(
    string Code,
    string Name,
    string AddressLine1,
    string City,
    string Country);

public sealed record UpdateWarehouseRequest(
    string Name,
    string AddressLine1,
    string City,
    string Country);

public sealed class CreateWarehouseValidator : AbstractValidator<CreateWarehouseRequest>
{
    public CreateWarehouseValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.AddressLine1).NotEmpty().MaximumLength(250);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
    }
}

public sealed class UpdateWarehouseValidator : AbstractValidator<UpdateWarehouseRequest>
{
    public UpdateWarehouseValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.AddressLine1).NotEmpty().MaximumLength(250);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
    }
}

public interface IWarehouseService
{
    Task<IReadOnlyList<WarehouseDto>> GetAllAsync(bool? isActive, CancellationToken ct);
    Task<WarehouseDto> GetByIdAsync(Guid id, CancellationToken ct);
    Task<WarehouseDto> CreateAsync(CreateWarehouseRequest request, CancellationToken ct);
    Task<WarehouseDto> UpdateAsync(Guid id, UpdateWarehouseRequest request, CancellationToken ct);
    Task SetActiveAsync(Guid id, bool isActive, CancellationToken ct);
}

public sealed class WarehouseService : IWarehouseService
{
    private readonly IAppDbContext _db;
    private readonly IValidator<CreateWarehouseRequest> _createValidator;
    private readonly IValidator<UpdateWarehouseRequest> _updateValidator;

    public WarehouseService(
        IAppDbContext db,
        IValidator<CreateWarehouseRequest> createValidator,
        IValidator<UpdateWarehouseRequest> updateValidator)
    {
        _db = db;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<IReadOnlyList<WarehouseDto>> GetAllAsync(bool? isActive, CancellationToken ct)
    {
        var query = _db.Warehouses.AsNoTracking();
        if (isActive.HasValue)
            query = query.Where(w => w.IsActive == isActive.Value);

        return await query
            .OrderBy(w => w.Code)
            .Select(w => MapToDto(w))
            .ToListAsync(ct);
    }

    public async Task<WarehouseDto> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var entity = await _db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, ct)
            ?? throw new NotFoundException(nameof(Warehouse), id);

        return MapToDto(entity);
    }

    public async Task<WarehouseDto> CreateAsync(CreateWarehouseRequest request, CancellationToken ct)
    {
        await _createValidator.ValidateAndThrowAsync(request, ct);

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (await _db.Warehouses.AnyAsync(w => w.Code == normalizedCode, ct))
            throw new ConflictException($"Warehouse with code '{normalizedCode}' already exists.");

        var entity = new Warehouse(normalizedCode, request.Name, request.AddressLine1, request.City, request.Country);
        _db.Warehouses.Add(entity);
        await _db.SaveChangesAsync(ct);

        return MapToDto(entity);
    }

    public async Task<WarehouseDto> UpdateAsync(Guid id, UpdateWarehouseRequest request, CancellationToken ct)
    {
        await _updateValidator.ValidateAndThrowAsync(request, ct);

        var entity = await _db.Warehouses.FirstOrDefaultAsync(w => w.Id == id, ct)
            ?? throw new NotFoundException(nameof(Warehouse), id);

        entity.Update(request.Name, request.AddressLine1, request.City, request.Country);
        await _db.SaveChangesAsync(ct);

        return MapToDto(entity);
    }

    public async Task SetActiveAsync(Guid id, bool isActive, CancellationToken ct)
    {
        var entity = await _db.Warehouses.FirstOrDefaultAsync(w => w.Id == id, ct)
            ?? throw new NotFoundException(nameof(Warehouse), id);

        if (isActive) entity.Activate();
        else entity.Deactivate();

        await _db.SaveChangesAsync(ct);
    }

    private static WarehouseDto MapToDto(Warehouse w) => new(
        w.Id, w.Code, w.Name, w.AddressLine1, w.City, w.Country, w.IsActive, w.CreatedAtUtc, w.UpdatedAtUtc);
}
