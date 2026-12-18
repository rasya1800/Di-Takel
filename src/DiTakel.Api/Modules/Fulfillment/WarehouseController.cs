using DiTakel.Application.Modules.Fulfillment;
using DiTakel.Application.Modules.Identity;
using DiTakel.Contracts.V1.Common;
using DiTakel.Contracts.V1.Warehouse;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiTakel.Api.Modules.Fulfillment;

/// <summary>WarehouseQueue, WarehouseShipments, WarehouseOrderDetail, WarehousePack, WarehouseShip, WarehouseDeliver (contracts/openapi.v1.json).</summary>
[ApiController]
[Route("api/v1/warehouse")]
[Authorize] // authenticated; the WAREHOUSE role is checked (and refusals audited) by WarehouseRoleFilter
[TypeFilter(typeof(WarehouseRoleFilter))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WarehouseController(IWarehouseOrders orders, ICurrentActor actor) : ControllerBase
{
    [HttpGet("queue")]
    public async Task<IActionResult> Queue([FromQuery] string? q, [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (!ValidPaging(q, page, pageSize) || !WireStatus.TryParseQueueFilter(status, out var filter)) return Problem400();
        return Ok(await orders.QueueAsync(q, page, pageSize, filter, ct));
    }

    [HttpGet("shipments")]
    public async Task<IActionResult> Shipments([FromQuery] string? q, [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (!ValidPaging(q, page, pageSize) || !WireStatus.TryParseShipmentFilter(status, out var filter)) return Problem400();
        return Ok(await orders.ShipmentsAsync(q, page, pageSize, filter, ct));
    }

    [HttpGet("orders/{id:long}")]
    public async Task<IActionResult> Detail(long id, CancellationToken ct)
    {
        if (id < 1) return Problem400();
        var detail = await orders.DetailAsync(id, ct);
        return detail is null ? NotFoundProblem() : Ok(detail);
    }

    [HttpPost("orders/{id:long}/pack")]
    public async Task<IActionResult> Pack(long id, [FromBody] Command body, CancellationToken ct)
    {
        if (body is null || id < 1 || !RowVersionCodec.TryDecode(body.RowVersion, out var version)) return Problem400();
        return ToResponse(await orders.PackAsync(id, version, CurrentWarehouseActor(), ct));
    }

    [HttpPost("orders/{id:long}/ship")]
    public async Task<IActionResult> Ship(long id, [FromBody] Ship body, CancellationToken ct)
    {
        if (body is null || id < 1 || !RowVersionCodec.TryDecode(body.RowVersion, out var version)) return Problem400();
        return ToResponse(await orders.ShipAsync(id, version, body.TrackingNo, body.Courier, body.ShippedAt, CurrentWarehouseActor(), ct));
    }

    [HttpPost("orders/{id:long}/deliver")]
    public async Task<IActionResult> Deliver(long id, [FromBody] Deliver body, CancellationToken ct)
    {
        if (body is null || id < 1 || !RowVersionCodec.TryDecode(body.RowVersion, out var version)) return Problem400();
        return ToResponse(await orders.DeliverAsync(id, version, body.RecipientName, body.DeliveredAt, CurrentWarehouseActor(), ct));
    }

    private WarehouseActor CurrentWarehouseActor() => new(actor.UserId, HttpContext.TraceIdentifier);

    private ObjectResult ToResponse(WarehouseResult result) => result.Outcome switch
    {
        WarehouseOutcome.Ok when result.Order is not null => Ok(result.Order),
        WarehouseOutcome.NotFound => NotFoundProblem(),
        WarehouseOutcome.StaleVersion => Conflict("STALE_VERSION", "Data sudah berubah. Muat ulang pesanan."),
        WarehouseOutcome.InvalidTransition => Conflict("INVALID_TRANSITION", "Status pesanan tidak memungkinkan aksi ini."),
        WarehouseOutcome.DuplicateTracking => Conflict("DUPLICATE_TRACKING", "Nomor resi sudah digunakan.",
            new Dictionary<string, string[]> { ["trackingNo"] = ["Nomor resi sudah digunakan."] }),
        WarehouseOutcome.InvalidTracking => BadRequest(new Problem("about:blank", "Permintaan tidak valid", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier,
            new Dictionary<string, string[]> { ["trackingNo"] = ["Format nomor resi tidak valid."] })),
        WarehouseOutcome.InvalidCourier => BadRequest(new Problem("about:blank", "Permintaan tidak valid", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier,
            new Dictionary<string, string[]> { ["courier"] = ["Kurir wajib dipilih."] })),
        WarehouseOutcome.InvalidRecipient => BadRequest(new Problem("about:blank", "Permintaan tidak valid", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier,
            new Dictionary<string, string[]> { ["recipientName"] = ["Nama penerima maksimal 100 karakter."] })),
        WarehouseOutcome.InvalidShipTime => BadRequest(new Problem("about:blank", "Permintaan tidak valid", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier,
            new Dictionary<string, string[]> { ["shippedAt"] = ["Tanggal kirim tidak boleh di masa depan atau sebelum order dibuat."] })),
        WarehouseOutcome.InvalidReceivedTime => BadRequest(new Problem("about:blank", "Permintaan tidak valid", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier,
            new Dictionary<string, string[]> { ["deliveredAt"] = ["Tanggal terima harus setelah tanggal kirim dan tidak di masa depan."] })),
        _ => StatusCode(500, new Problem("about:blank", "Terjadi kesalahan", 500, "INTERNAL_ERROR", HttpContext.TraceIdentifier))
    };

    private static bool ValidPaging(string? q, int page, int pageSize) =>
        (q is null || q.Trim().Length <= 100) && page is >= 1 and <= 10000 && pageSize is >= 1 and <= 100;

    private BadRequestObjectResult Problem400() =>
        BadRequest(new Problem("about:blank", "Permintaan tidak valid", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier));

    private NotFoundObjectResult NotFoundProblem() =>
        NotFound(new Problem("about:blank", "Tidak ditemukan", 404, "NOT_FOUND", HttpContext.TraceIdentifier));

    private ConflictObjectResult Conflict(string code, string title, IReadOnlyDictionary<string, string[]>? errors = null) =>
        Conflict(new Problem("about:blank", title, 409, code, HttpContext.TraceIdentifier, errors));
}
