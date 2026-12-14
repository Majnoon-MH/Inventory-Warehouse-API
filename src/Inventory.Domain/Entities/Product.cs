using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;

namespace Inventory.Domain.Entities;

public sealed class Product
{
    private Product() { }

    public Product(
        string sku,
        string name,
        Guid categoryId,
        UnitOfMeasure unitOfMeasure,
        decimal unitPrice,
        decimal minimumStockThreshold,
        string? barcode = null,
        string? description = null)
    {
        if (string.IsNullOrWhiteSpace(sku))
            throw new DomainException("Product SKU is required.");

        Id = Guid.NewGuid();
        Sku = sku.Trim().ToUpperInvariant();
        Update(name, categoryId, unitOfMeasure, unitPrice, minimumStockThreshold, barcode, description);
        IsActive = true;
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = CreatedAtUtc;
    }

    public Guid Id { get; private set; }
    public string Sku { get; private set; } = string.Empty;
    public string? Barcode { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public Guid CategoryId { get; private set; }
    public Category Category { get; private set; } = null!;
    public UnitOfMeasure UnitOfMeasure { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal MinimumStockThreshold { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public void Update(
        string name,
        Guid categoryId,
        UnitOfMeasure unitOfMeasure,
        decimal unitPrice,
        decimal minimumStockThreshold,
        string? barcode,
        string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Product name is required.");
        if (categoryId == Guid.Empty)
            throw new DomainException("CategoryId is required.");
        if (unitPrice < 0)
            throw new DomainException("UnitPrice cannot be negative.");
        if (minimumStockThreshold < 0)
            throw new DomainException("MinimumStockThreshold cannot be negative.");

        Name = name.Trim();
        CategoryId = categoryId;
        UnitOfMeasure = unitOfMeasure;
        UnitPrice = decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero);
        MinimumStockThreshold = decimal.Round(minimumStockThreshold, 4, MidpointRounding.AwayFromZero);
        Barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void Deactivate()
    {
        IsActive = false;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void Activate()
    {
        IsActive = true;
        UpdatedAtUtc = DateTime.UtcNow;
    }
}
