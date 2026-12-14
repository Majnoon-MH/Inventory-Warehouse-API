using Inventory.Application.Idempotency;

namespace Inventory.UnitTests.Application;

public sealed class IdempotencyHashTests
{
    [Fact]
    public void ComputeRequestHash_SamePayload_ProducesDeterministicSha256()
    {
        var p1 = new { WarehouseId = Guid.Parse("11111111-1111-1111-1111-111111111111"), Quantity = 25m };
        var p2 = new { WarehouseId = Guid.Parse("11111111-1111-1111-1111-111111111111"), Quantity = 25m };
        var p3 = new { WarehouseId = Guid.Parse("11111111-1111-1111-1111-111111111111"), Quantity = 26m };

        Assert.Equal(IdempotencyService.ComputeRequestHash(p1), IdempotencyService.ComputeRequestHash(p2));
        Assert.NotEqual(IdempotencyService.ComputeRequestHash(p1), IdempotencyService.ComputeRequestHash(p3));
    }
}
