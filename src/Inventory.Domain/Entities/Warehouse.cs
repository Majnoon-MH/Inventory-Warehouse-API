using Inventory.Domain.Exceptions;

namespace Inventory.Domain.Entities;

public sealed class Warehouse
{
    private Warehouse() { }

    public Warehouse(string code, string name, string addressLine1, string city, string country)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Warehouse code is required.");

        Id = Guid.NewGuid();
        Code = code.Trim().ToUpperInvariant();
        Update(name, addressLine1, city, country);
        IsActive = true;
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = CreatedAtUtc;
    }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string AddressLine1 { get; private set; } = string.Empty;
    public string City { get; private set; } = string.Empty;
    public string Country { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public void Update(string name, string addressLine1, string city, string country)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Warehouse name is required.");
        if (string.IsNullOrWhiteSpace(addressLine1))
            throw new DomainException("Warehouse address is required.");
        if (string.IsNullOrWhiteSpace(city))
            throw new DomainException("Warehouse city is required.");
        if (string.IsNullOrWhiteSpace(country))
            throw new DomainException("Warehouse country is required.");

        Name = name.Trim();
        AddressLine1 = addressLine1.Trim();
        City = city.Trim();
        Country = country.Trim();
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
