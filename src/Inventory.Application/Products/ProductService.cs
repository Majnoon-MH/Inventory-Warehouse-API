using FluentValidation;
using Inventory.Application.Abstractions;
using Inventory.Application.Common;
using Inventory.Domain.Entities;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Products;

public sealed record ProductDto(
    Guid Id,
    string Sku,
    string? Barcode,
    string Name,
    string? Description,
    Guid CategoryId,
    string CategoryName,
    UnitOfMeasure UnitOfMeasure,
    decimal UnitPrice,
    decimal MinimumStockThreshold,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record CreateProductRequest(
    string Sku,
    string Name,
    Guid CategoryId,
    UnitOfMeasure UnitOfMeasure,
    decimal UnitPrice,
    decimal MinimumStockThreshold,
    string? Barcode,
    string? Description);

public sealed record UpdateProductRequest(
    string Name,
    Guid CategoryId,
    UnitOfMeasure UnitOfMeasure,
    decimal UnitPrice,
    decimal MinimumStockThreshold,
    string? Barcode,
    string? Description);

public sealed record ProductQuery(
    string? Search = null,
    Guid? CategoryId = null,
    bool? IsActive = null,
    string? SortBy = "name",
    bool SortDesc = false,
    int PageNumber = 1,
    int PageSize = 20);

public sealed class CreateProductValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductValidator()
    {
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.UnitOfMeasure).IsInEnum();
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinimumStockThreshold).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Barcode).MaximumLength(64);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

public sealed class UpdateProductValidator : AbstractValidator<UpdateProductRequest>
{
    public UpdateProductValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.UnitOfMeasure).IsInEnum();
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinimumStockThreshold).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Barcode).MaximumLength(64);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

public interface IProductService
{
    Task<PagedResult<ProductDto>> GetPagedAsync(ProductQuery query, CancellationToken ct);
    Task<ProductDto> GetByIdAsync(Guid id, CancellationToken ct);
    Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken ct);
    Task<ProductDto> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken ct);
    Task SetActiveAsync(Guid id, bool isActive, CancellationToken ct);
}

public sealed class ProductService : IProductService
{
    private readonly IAppDbContext _db;
    private readonly IValidator<CreateProductRequest> _createValidator;
    private readonly IValidator<UpdateProductRequest> _updateValidator;

    public ProductService(
        IAppDbContext db,
        IValidator<CreateProductRequest> createValidator,
        IValidator<UpdateProductRequest> updateValidator)
    {
        _db = db;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<PagedResult<ProductDto>> GetPagedAsync(ProductQuery query, CancellationToken ct)
    {
        var pageNumber = Math.Max(1, query.PageNumber);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var products = _db.Products.AsNoTracking().Include(p => p.Category).AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            products = products.Where(p =>
                p.Name.Contains(term) ||
                p.Sku.Contains(term) ||
                (p.Barcode != null && p.Barcode.Contains(term)));
        }

        if (query.CategoryId.HasValue)
            products = products.Where(p => p.CategoryId == query.CategoryId.Value);

        if (query.IsActive.HasValue)
            products = products.Where(p => p.IsActive == query.IsActive.Value);

        products = (query.SortBy?.ToLowerInvariant(), query.SortDesc) switch
        {
            ("sku", false) => products.OrderBy(p => p.Sku),
            ("sku", true) => products.OrderByDescending(p => p.Sku),
            ("price", false) => products.OrderBy(p => p.UnitPrice),
            ("price", true) => products.OrderByDescending(p => p.UnitPrice),
            ("created", false) => products.OrderBy(p => p.CreatedAtUtc),
            ("created", true) => products.OrderByDescending(p => p.CreatedAtUtc),
            (_, true) => products.OrderByDescending(p => p.Name),
            _ => products.OrderBy(p => p.Name)
        };

        var totalCount = await products.CountAsync(ct);
        var items = await products
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(p => MapToDto(p))
            .ToListAsync(ct);

        return new PagedResult<ProductDto>(items, pageNumber, pageSize, totalCount);
    }

    public async Task<ProductDto> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var entity = await _db.Products.AsNoTracking()
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException(nameof(Product), id);

        return MapToDto(entity);
    }

    public async Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken ct)
    {
        await _createValidator.ValidateAndThrowAsync(request, ct);

        var category = await _db.Categories.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CategoryId, ct)
            ?? throw new NotFoundException(nameof(Category), request.CategoryId);

        if (!category.IsActive)
            throw new DomainException("Cannot assign a product to an inactive category.");

        var normalizedSku = request.Sku.Trim().ToUpperInvariant();
        if (await _db.Products.AnyAsync(p => p.Sku == normalizedSku, ct))
            throw new ConflictException($"Product with SKU '{normalizedSku}' already exists.");

        var normalizedBarcode = string.IsNullOrWhiteSpace(request.Barcode) ? null : request.Barcode.Trim();
        if (normalizedBarcode is not null && await _db.Products.AnyAsync(p => p.Barcode == normalizedBarcode, ct))
            throw new ConflictException($"Product with barcode '{normalizedBarcode}' already exists.");

        var entity = new Product(
            normalizedSku,
            request.Name,
            request.CategoryId,
            request.UnitOfMeasure,
            request.UnitPrice,
            request.MinimumStockThreshold,
            normalizedBarcode,
            request.Description);

        _db.Products.Add(entity);
        await _db.SaveChangesAsync(ct);

        return new ProductDto(
            entity.Id, entity.Sku, entity.Barcode, entity.Name, entity.Description,
            entity.CategoryId, category.Name, entity.UnitOfMeasure, entity.UnitPrice,
            entity.MinimumStockThreshold, entity.IsActive, entity.CreatedAtUtc, entity.UpdatedAtUtc);
    }

    public async Task<ProductDto> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken ct)
    {
        await _updateValidator.ValidateAndThrowAsync(request, ct);

        var entity = await _db.Products.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException(nameof(Product), id);

        var category = await _db.Categories.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CategoryId, ct)
            ?? throw new NotFoundException(nameof(Category), request.CategoryId);

        if (!category.IsActive)
            throw new DomainException("Cannot assign a product to an inactive category.");

        var normalizedBarcode = string.IsNullOrWhiteSpace(request.Barcode) ? null : request.Barcode.Trim();
        if (normalizedBarcode is not null && await _db.Products.AnyAsync(p => p.Id != id && p.Barcode == normalizedBarcode, ct))
            throw new ConflictException($"Product with barcode '{normalizedBarcode}' already exists.");

        entity.Update(
            request.Name,
            request.CategoryId,
            request.UnitOfMeasure,
            request.UnitPrice,
            request.MinimumStockThreshold,
            normalizedBarcode,
            request.Description);

        await _db.SaveChangesAsync(ct);

        return new ProductDto(
            entity.Id, entity.Sku, entity.Barcode, entity.Name, entity.Description,
            entity.CategoryId, category.Name, entity.UnitOfMeasure, entity.UnitPrice,
            entity.MinimumStockThreshold, entity.IsActive, entity.CreatedAtUtc, entity.UpdatedAtUtc);
    }

    public async Task SetActiveAsync(Guid id, bool isActive, CancellationToken ct)
    {
        var entity = await _db.Products.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException(nameof(Product), id);

        if (isActive) entity.Activate();
        else entity.Deactivate();

        await _db.SaveChangesAsync(ct);
    }

    private static ProductDto MapToDto(Product p) => new(
        p.Id, p.Sku, p.Barcode, p.Name, p.Description,
        p.CategoryId, p.Category?.Name ?? string.Empty,
        p.UnitOfMeasure, p.UnitPrice, p.MinimumStockThreshold,
        p.IsActive, p.CreatedAtUtc, p.UpdatedAtUtc);
}
