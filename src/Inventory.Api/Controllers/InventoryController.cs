using Inventory.Application.Common;
using Inventory.Application.Idempotency;
using Inventory.Application.Inventory;
using Inventory.Application.Security;
using Inventory.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[ApiController]
[Route("api/inventory")]
[Authorize(Policy = Policies.ReadAccess)]
public sealed class InventoryController : ControllerBase
{
    private readonly IInventoryService _service;
    private readonly IIdempotencyService _idempotency;

    public InventoryController(IInventoryService service, IIdempotencyService idempotency)
    {
        _service = service;
        _idempotency = idempotency;
    }

    [HttpGet("stock")]
    public async Task<ActionResult<IReadOnlyList<StockBalanceDto>>> GetStockOverview(
        [FromQuery] Guid? warehouseId,
        [FromQuery] Guid? productId,
        [FromQuery] bool lowStockOnly = false,
        CancellationToken ct = default)
        => Ok(await _service.GetStockOverviewAsync(warehouseId, productId, lowStockOnly, ct));

    [HttpGet("movements")]
    public async Task<ActionResult<PagedResult<InventoryMovementDto>>> GetMovements(
        [FromQuery] Guid? warehouseId,
        [FromQuery] Guid? productId,
        [FromQuery] MovementType? movementType,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
        => Ok(await _service.GetMovementsAsync(new MovementQuery(warehouseId, productId, movementType, fromUtc, toUtc, pageNumber, pageSize), ct));

    [HttpPost("stock-in")]
    [Authorize(Policy = Policies.InventoryOperations)]
    public async Task<ActionResult<InventoryMovementDto>> StockIn(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] StockInRequest request,
        CancellationToken ct)
        => Ok(await _idempotency.ExecuteAsync(idempotencyKey, "POST:/api/inventory/stock-in", request, () => _service.StockInAsync(request, ct), ct));

    [HttpPost("stock-out")]
    [Authorize(Policy = Policies.InventoryOperations)]
    public async Task<ActionResult<InventoryMovementDto>> StockOut(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] StockOutRequest request,
        CancellationToken ct)
        => Ok(await _idempotency.ExecuteAsync(idempotencyKey, "POST:/api/inventory/stock-out", request, () => _service.StockOutAsync(request, ct), ct));

    [HttpPost("adjustments")]
    [Authorize(Policy = Policies.WarehouseManagement)]
    public async Task<ActionResult<InventoryMovementDto>> Adjust(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] StockAdjustmentRequest request,
        CancellationToken ct)
        => Ok(await _idempotency.ExecuteAsync(idempotencyKey, "POST:/api/inventory/adjustments", request, () => _service.AdjustStockAsync(request, ct), ct));

    [HttpPost("movements/{movementId:guid}/reverse")]
    [Authorize(Policy = Policies.WarehouseManagement)]
    public async Task<ActionResult<InventoryMovementDto>> Reverse(
        Guid movementId,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] ReverseMovementRequest request,
        CancellationToken ct)
        => Ok(await _idempotency.ExecuteAsync(idempotencyKey, $"POST:/api/inventory/movements/{movementId}/reverse", request, () => _service.ReverseMovementAsync(movementId, request, ct), ct));

    [HttpGet("reconcile")]
    [Authorize(Policy = Policies.WarehouseManagement)]
    public async Task<ActionResult<ReconciliationReportDto>> Reconcile([FromQuery] Guid? warehouseId, CancellationToken ct)
        => Ok(await _service.ReconcileAsync(warehouseId, ct));
}
