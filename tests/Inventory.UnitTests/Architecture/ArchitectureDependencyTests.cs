using Inventory.Domain.Entities;

namespace Inventory.UnitTests.Architecture;

public sealed class ArchitectureDependencyTests
{
    [Fact]
    public void DomainAssembly_ShouldNotReferenceApplicationInfrastructureOrEfCore()
    {
        var domainAssembly = typeof(Product).Assembly;
        var referencedNames = domainAssembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.DoesNotContain(referencedNames, n => n is not null && n.StartsWith("Inventory.Application", StringComparison.Ordinal));
        Assert.DoesNotContain(referencedNames, n => n is not null && n.StartsWith("Inventory.Infrastructure", StringComparison.Ordinal));
        Assert.DoesNotContain(referencedNames, n => n is not null && n.StartsWith("Inventory.Api", StringComparison.Ordinal));
        Assert.DoesNotContain(referencedNames, n => n is not null && n.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        Assert.DoesNotContain(referencedNames, n => n is not null && n.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }
}
