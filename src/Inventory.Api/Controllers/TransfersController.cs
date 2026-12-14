using Inventory.Application.Idempotency;
using Inventory.Application.Security;
using Inventory.Application.Transfers;
using Inventory.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[ApiController]
[Route("api/transfers")]
[Authorize(Policy = Policies.ReadAccess)]
public sealed class TransfersController : ControllerBase
{
    private readonly ITransferService _service;
    private readonly IIdempotencyService _idempotency;

    public TransfersController(ITransferService service, IIdempotencyService idempotency)
    {
        _service = service;
        _idempotency = idempotency;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TransferDto>>> GetAll(
        [FromQuery] TransferStatus? status,
        [FromQuery] Guid? warehouseId,
        CancellationToken ct = default)
        => Ok(await _service.GetAllAsync(status, warehouseId, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TransferDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _service.GetByIdAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = Policies.InventoryOperations)]
    public async Task<ActionResult<TransferDto>> Create(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] CreateTransferRequest request,
        CancellationToken ct)
    {
        var created = await _idempotency.ExecuteAsync(
            idempotencyKey, "POST:/api/transfers", request, () => _service.CreateAsync(request, ct), ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPost("{id:guid}/complete")]
    [Authorize(Policy = Policies.WarehouseManagement)]
    public async Task<ActionResult<TransferDto>> Complete(
        Guid id,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
        => Ok(await _idempotency.ExecuteAsync(
            idempotencyKey, $"POST:/api/transfers/{id}/complete", new { id }, () => _service.CompleteAsync(id, ct), ct));

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = Policies.WarehouseManagement)]
    public async Task<ActionResult<TransferDto>> Cancel(Guid id, [FromBody] CancelTransferRequest? request, CancellationToken ct)
        => Ok(await _service.CancelAsync(id, request, ct));
}
