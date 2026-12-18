using DiTakel.Application.Modules.Fulfillment;
using DiTakel.Application.Modules.Dashboard;
using DiTakel.Application.Modules.Identity;
using DiTakel.Contracts.V1.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiTakel.Api.Modules.Dashboard;

/// <summary>
/// GET /api/v1/dashboard (operation Dashboard, all roles). All results use the verified actor's role scope.
/// </summary>
[ApiController]
[Route("api/v1/dashboard")]
[Authorize(Policy = "DashboardView")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController(IWarehouseOrders warehouse, IDashboardReader dashboard, ICurrentActor actor) : ControllerBase
{
    [HttpGet("")]
    public async Task<IActionResult> Get(CancellationToken ct) => actor.Role switch
    {
        "WAREHOUSE" => Ok(await warehouse.DashboardAsync(ct)),
        "DEALER" or "SALES_ADMIN" or "ADMIN" => Ok(await dashboard.ReadAsync(actor.Role, actor.DealerId, ct)),
        _ => Forbid()
    };
}
