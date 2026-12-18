using DiTakel.Contracts.V1.Auth;
using DiTakel.Contracts.V1.Common;
using DiTakel.Contracts.V1.Warehouse;
using DeliverBody = DiTakel.Contracts.V1.Warehouse.Deliver;
using DiTakel.Web.Areas.Warehouse.Clients;
using DiTakel.Web.Areas.Warehouse.Models;
using DiTakel.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace DiTakel.Web.Areas.Warehouse.Controllers;

/// <summary>
/// Antrean Fulfillment, Status Pengiriman and order detail for WAREHOUSE (T08).
/// The Web checks the role for navigation; the API repeats every role, scope, state and version check.
/// Antiforgery is enforced globally on every POST (AutoValidateAntiforgeryToken in Program.cs).
/// </summary>
[Area("Warehouse")]
[Route("warehouse")]
public sealed class WarehouseController(IHttpClientFactory httpClientFactory) : Controller
{
    private WarehouseApi Api => new(httpClientFactory.CreateClient(WarehouseApi.ClientName));

    [HttpGet("")]
    public IActionResult Index() => SeeOther("/warehouse/dashboard");

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        if (Gate() is { } denied) return denied;
        var dashboard = await Api.DashboardAsync(Bearer(), ct);
        if (!dashboard.Ok) return ErrorView(dashboard.Status);
        var queue = await Api.QueueAsync(Bearer(), null, null, 1, ct);
        if (!queue.Ok) return ErrorView(queue.Status);
        var next = queue.Value! with { Items = queue.Value!.Items.Take(5).ToList() };
        return View(new DashboardViewModel(dashboard.Value!, next));
    }

    [HttpGet("queue")]
    public async Task<IActionResult> Queue(string? q, string? status, int page = 1, CancellationToken ct = default)
    {
        if (Gate() is { } denied) return denied;
        var filter = status is "READY_FOR_FULFILLMENT" or "PACKING" ? status : null;
        var result = await Api.QueueAsync(Bearer(), Clean(q), filter, Math.Clamp(page, 1, 10000), ct);
        return result.Ok ? View(new QueueViewModel(result.Value!, Clean(q), filter)) : ErrorView(result.Status);
    }

    [HttpGet("shipments")]
    public async Task<IActionResult> Shipments(string? q, string? status, int page = 1, CancellationToken ct = default)
    {
        if (Gate() is { } denied) return denied;
        // Default view = the active list (SHIPPED); delivered orders leave it (spec 07 2.4). "ALL" shows both.
        var view = status is "SHIPPED" or "DELIVERED" or "ALL" ? status : "SHIPPED";
        var result = await Api.ShipmentsAsync(Bearer(), Clean(q), view == "ALL" ? null : view, Math.Clamp(page, 1, 10000), ct);
        return result.Ok ? View(new ShipmentsViewModel(result.Value!, Clean(q), view)) : ErrorView(result.Status);
    }

    [HttpGet("orders/{id:long}")]
    public async Task<IActionResult> Detail(long id, string? done, CancellationToken ct)
    {
        if (Gate() is { } denied) return denied;
        if (id < 1) return ErrorView(StatusCodes.Status404NotFound);
        var result = await Api.DetailAsync(Bearer(), id, ct);
        return result.Ok ? View(new OrderDetailViewModel(result.Value!, WarehouseDisplay.DoneMessage(done, result.Value!), null)) : ErrorView(result.Status);
    }

    [HttpPost("orders/{id:long}/pack")]
    public async Task<IActionResult> Pack(long id, [FromForm] CommandForm form, CancellationToken ct)
    {
        if (Gate() is { } denied) return denied;
        if (form is null) return ErrorView(StatusCodes.Status400BadRequest);
        var result = await Api.PackAsync(Bearer(), id, new Command(form.RowVersion ?? ""), ct);
        return await AfterCommandAsync(id, result, "packed", null, null, ct);
    }

    [HttpPost("orders/{id:long}/ship")]
    public async Task<IActionResult> Ship(long id, [FromForm] ShipForm form, CancellationToken ct)
    {
        if (Gate() is { } denied) return denied;
        if (form is null) return ErrorView(StatusCodes.Status400BadRequest);
        var tracking = WarehouseDisplay.NormalizeTracking(form.TrackingNo);
        var input = new ShipInput(tracking, form.Courier, form.ShippedAt, null);
        if (!WarehouseDisplay.IsValidTracking(tracking) || form.Courier is null || !WarehouseCouriers.All.Contains(form.Courier, StringComparer.Ordinal))
            return await ReshowAsync(id, null, input with { FieldError = WarehouseDisplay.Msg("MSG-53") }, null, ct);
        if (!WarehouseDisplay.TryParseWib(form.ShippedAt, out var shippedAt) || shippedAt > DateTimeOffset.UtcNow.AddMinutes(1))
            return await ReshowAsync(id, null, input with { FieldError = "Tanggal kirim wajib diisi dan tidak boleh di masa depan." }, null, ct);
        var result = await Api.ShipAsync(Bearer(), id, new Ship(form.RowVersion ?? "", tracking, form.Courier, shippedAt), ct);
        return await AfterCommandAsync(id, result, "shipped", input, null, ct);
    }

    [HttpPost("orders/{id:long}/deliver")]
    public async Task<IActionResult> Deliver(long id, [FromForm] DeliverForm form, CancellationToken ct)
    {
        if (Gate() is { } denied) return denied;
        if (form is null) return ErrorView(StatusCodes.Status400BadRequest);
        var recipient = string.IsNullOrWhiteSpace(form.RecipientName) ? null : form.RecipientName.Trim();
        var input = new DeliverInput(recipient, form.DeliveredAt, null);
        if (recipient is { Length: > 100 })
            return await ReshowAsync(id, null, null, input with { FieldError = "Nama penerima maksimal 100 karakter." }, ct);
        if (!WarehouseDisplay.TryParseWib(form.DeliveredAt, out var deliveredAt) || deliveredAt > DateTimeOffset.UtcNow.AddMinutes(1))
            return await ReshowAsync(id, null, null, input with { FieldError = WarehouseDisplay.Msg("MSG-61") }, ct);
        var result = await Api.DeliverAsync(Bearer(), id, new DeliverBody(form.RowVersion ?? "", recipient, deliveredAt), ct);
        return await AfterCommandAsync(id, result, "delivered", null, input, ct);
    }

    private async Task<IActionResult> AfterCommandAsync(long id, ApiResult<OrderDetail> result, string done, ShipInput? ship, DeliverInput? deliver, CancellationToken ct)
    {
        if (result.Ok) return SeeOther($"/warehouse/orders/{id}?done={done}");
        var field = result.Problem?.Errors?.Keys.FirstOrDefault();
        return (result.Status, result.Code) switch
        {
            (409, "STALE_VERSION" or "INVALID_TRANSITION") => await ReshowAsync(id, WarehouseDisplay.Msg("MSG-42"), null, null, ct),
            (409, "DUPLICATE_TRACKING") => await ReshowAsync(id, null, ship! with { FieldError = WarehouseDisplay.Msg("MSG-52") }, null, ct),
            (400, _) when ship is not null && field == "shippedAt" => await ReshowAsync(id, null, ship with { FieldError = "Tanggal kirim tidak boleh di masa depan atau sebelum order dibuat." }, null, ct),
            (400, _) when ship is not null => await ReshowAsync(id, null, ship with { FieldError = WarehouseDisplay.Msg("MSG-53") }, null, ct),
            (400, _) when deliver is not null && field == "deliveredAt" => await ReshowAsync(id, null, null, deliver with { FieldError = WarehouseDisplay.Msg("MSG-61") }, ct),
            (400, _) when deliver is not null => await ReshowAsync(id, null, null, deliver with { FieldError = "Nama penerima tidak valid." }, ct),
            (400, _) => await ReshowAsync(id, "Permintaan tidak valid. Muat ulang halaman lalu coba lagi.", null, null, ct),
            _ => ErrorView(result.Status)
        };
    }

    /// <summary>Re-reads the order from the API (server truth) and shows it with the message. Never re-uses stale client data.</summary>
    private async Task<IActionResult> ReshowAsync(long id, string? error, ShipInput? ship, DeliverInput? deliver, CancellationToken ct)
    {
        var fresh = await Api.DetailAsync(Bearer(), id, ct);
        if (!fresh.Ok) return ErrorView(fresh.Status);
        Response.StatusCode = ship?.FieldError is not null || deliver?.FieldError is not null ? StatusCodes.Status400BadRequest : StatusCodes.Status409Conflict;
        return View("Detail", new OrderDetailViewModel(fresh.Value!, null, error, ship, deliver));
    }

    private IActionResult? Gate()
    {
        if (HttpContext.Items["DiTakel.Actor"] is not Actor actor || HttpContext.Items["DiTakel.Ticket"] is not SessionTicketVault.Ticket { AccessToken: not null })
            return Redirect("/auth/login");
        return actor.Role == "WAREHOUSE" ? null : ErrorView(StatusCodes.Status403Forbidden);
    }

    private string Bearer() => ((SessionTicketVault.Ticket)HttpContext.Items["DiTakel.Ticket"]!).AccessToken!;

    private static string? Clean(string? q)
    {
        var term = q?.Trim();
        return string.IsNullOrEmpty(term) ? null : term.Length > 100 ? term[..100] : term;
    }

    private StatusCodeResult SeeOther(string localUrl)
    {
        Response.Headers.Location = localUrl;
        return StatusCode(StatusCodes.Status303SeeOther);
    }

    /// <summary>API unreachable or timed out: fail closed with a generic page, no exception detail (SEC-15).</summary>
    public override void OnActionExecuted(Microsoft.AspNetCore.Mvc.Filters.ActionExecutedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Exception is HttpRequestException or TaskCanceledException && !HttpContext.RequestAborted.IsCancellationRequested)
        {
            context.Result = ErrorView(StatusCodes.Status503ServiceUnavailable);
            context.ExceptionHandled = true;
        }
    }

    private ViewResult ErrorView(int status)
    {
        var model = status switch
        {
            400 => new WarehouseErrorViewModel(400, "Permintaan tidak valid", "Muat ulang halaman lalu coba lagi."),
            401 => new WarehouseErrorViewModel(401, "Sesi berakhir", "Silakan masuk kembali."),
            403 => new WarehouseErrorViewModel(403, "Akses ditolak", "Halaman ini hanya untuk Petugas Gudang."),
            404 => new WarehouseErrorViewModel(404, "Pesanan tidak ditemukan", "Pesanan tidak ada atau belum diserahkan ke gudang."),
            429 => new WarehouseErrorViewModel(429, "Terlalu banyak permintaan", "Tunggu sebentar lalu coba lagi."),
            _ => new WarehouseErrorViewModel(503, "Layanan belum tersedia", "Server sedang tidak dapat dihubungi. Coba lagi nanti.")
        };
        Response.StatusCode = model.Status;
        return View("Problem", model);
    }
}
