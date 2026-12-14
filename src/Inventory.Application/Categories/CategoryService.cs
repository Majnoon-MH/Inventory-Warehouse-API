using FluentValidation;
using Inventory.Application.Abstractions;
using Inventory.Domain.Entities;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Categories;

public sealed record CategoryDto(Guid Id, string Name, string? Description, bool IsActive, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);
public sealed record CreateCategoryRequest(string Name, string? Description);
public sealed record UpdateCategoryRequest(string Name, string? Description);

public sealed class CreateCategoryValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public sealed class UpdateCategoryValidator : AbstractValidator<UpdateCategoryRequest>
{
    public UpdateCategoryValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool? isActive, CancellationToken ct);
    Task<CategoryDto> GetByIdAsync(Guid id, CancellationToken ct);
    Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken ct);
    Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken ct);
    Task SetActiveAsync(Guid id, bool isActive, CancellationToken ct);
}

public sealed class CategoryService : ICategoryService
{
    private readonly IAppDbContext _db;
    private readonly IValidator<CreateCategoryRequest> _createValidator;
    private readonly IValidator<UpdateCategoryRequest> _updateValidator;

    public CategoryService(
        IAppDbContext db,
        IValidator<CreateCategoryRequest> createValidator,
        IValidator<UpdateCategoryRequest> updateValidator)
    {
        _db = db;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool? isActive, CancellationToken ct)
    {
        var query = _db.Categories.AsNoTracking();
        if (isActive.HasValue)
            query = query.Where(c => c.IsActive == isActive.Value);

        return await query
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Description, c.IsActive, c.CreatedAtUtc, c.UpdatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<CategoryDto> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var entity = await _db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException(nameof(Category), id);

        return new CategoryDto(entity.Id, entity.Name, entity.Description, entity.IsActive, entity.CreatedAtUtc, entity.UpdatedAtUtc);
    }

    public async Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken ct)
    {
        await _createValidator.ValidateAndThrowAsync(request, ct);

        var normalizedName = request.Name.Trim();
        var exists = await _db.Categories.AnyAsync(c => c.Name == normalizedName, ct);
        if (exists)
            throw new ConflictException($"Category with name '{normalizedName}' already exists.");

        var entity = new Category(normalizedName, request.Description);
        _db.Categories.Add(entity);
        await _db.SaveChangesAsync(ct);

        return new CategoryDto(entity.Id, entity.Name, entity.Description, entity.IsActive, entity.CreatedAtUtc, entity.UpdatedAtUtc);
    }

    public async Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken ct)
    {
        await _updateValidator.ValidateAndThrowAsync(request, ct);

        var entity = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException(nameof(Category), id);

        var normalizedName = request.Name.Trim();
        var duplicate = await _db.Categories.AnyAsync(c => c.Id != id && c.Name == normalizedName, ct);
        if (duplicate)
            throw new ConflictException($"Category with name '{normalizedName}' already exists.");

        entity.Update(normalizedName, request.Description);
        await _db.SaveChangesAsync(ct);

        return new CategoryDto(entity.Id, entity.Name, entity.Description, entity.IsActive, entity.CreatedAtUtc, entity.UpdatedAtUtc);
    }

    public async Task SetActiveAsync(Guid id, bool isActive, CancellationToken ct)
    {
        var entity = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException(nameof(Category), id);

        if (isActive) entity.Activate();
        else entity.Deactivate();

        await _db.SaveChangesAsync(ct);
    }
}
