using Inventory.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[ApiController]
[Route("api/warehouse-access")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class WarehouseAccessController : ControllerBase
{
    private readonly IWarehouseAuthorizationService _service;

    public WarehouseAccessController(IWarehouseAuthorizationService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WarehouseAccessDto>>> GetAssignments(
        [FromQuery] string? userId,
        [FromQuery] Guid? warehouseId,
        CancellationToken ct)
        => Ok(await _service.GetAssignmentsAsync(userId, warehouseId, ct));

    [HttpPost]
    public async Task<ActionResult<WarehouseAccessDto>> Grant([FromBody] AssignWarehouseAccessRequest request, CancellationToken ct)
        => Ok(await _service.GrantAccessAsync(request, ct));

    [HttpDelete]
    public async Task<IActionResult> Revoke([FromQuery] string userId, [FromQuery] Guid warehouseId, CancellationToken ct)
    {
        await _service.RevokeAccessAsync(userId, warehouseId, ct);
        return NoContent();
    }
}
