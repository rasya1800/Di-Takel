using DiTakel.Application.Modules.Fulfillment;
using DiTakel.Application.Modules.Identity;
using DiTakel.Contracts.V1.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiTakel.Api.Modules.Dashboard;

/// <summary>
/// GET /api/v1/dashboard (operation Dashboard, all roles). Only the WAREHOUSE part (T09, Farrel) is implemented.
/// Dealer and Sales parts belong to Andry and Dicky; until they add theirs, those roles get an explicit 501
/// (allowed by docs/05 for authorized placeholders). Shared endpoint: needs team review.
/// </summary>
[ApiController]
[Route("api/v1/dashboard")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController(IWarehouseOrders warehouse, ICurrentActor actor) : ControllerBase
{
    [HttpGet("")]
    public async Task<IActionResult> Get(CancellationToken ct) => actor.Role switch
    {
        "WAREHOUSE" => Ok(await warehouse.DashboardAsync(ct)),
        _ => StatusCode(StatusCodes.Status501NotImplemented,
            new Problem("about:blank", "Belum tersedia", 501, "NOT_IMPLEMENTED", HttpContext.TraceIdentifier))
    };
}
