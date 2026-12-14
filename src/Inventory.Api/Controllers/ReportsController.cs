using Inventory.Application.Inventory;
using Inventory.Application.Reports;
using Inventory.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = Policies.ReadAccess)]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportService _service;

    public ReportsController(IReportService service) => _service = service;

    [HttpGet("current-stock")]
    public async Task<ActionResult<IReadOnlyList<StockBalanceDto>>> CurrentStock([FromQuery] Guid? warehouseId, CancellationToken ct)
        => Ok(await _service.GetCurrentStockReportAsync(warehouseId, ct));

    [HttpGet("low-stock")]
    public async Task<ActionResult<IReadOnlyList<StockBalanceDto>>> LowStock([FromQuery] Guid? warehouseId, CancellationToken ct)
        => Ok(await _service.GetLowStockReportAsync(warehouseId, ct));

    [HttpGet("warehouse-summary")]
    public async Task<ActionResult<IReadOnlyList<WarehouseSummaryDto>>> WarehouseSummary(CancellationToken ct)
        => Ok(await _service.GetWarehouseSummaryAsync(ct));

    [HttpGet("inbound-outbound")]
    public async Task<ActionResult<IReadOnlyList<InboundOutboundSummaryDto>>> InboundOutbound(
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] Guid? warehouseId,
        CancellationToken ct = default)
        => Ok(await _service.GetInboundOutboundReportAsync(fromUtc, toUtc, warehouseId, ct));
}
