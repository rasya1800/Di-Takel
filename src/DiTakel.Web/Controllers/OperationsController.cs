using DiTakel.Contracts.V1.Common;
using DiTakel.Web.Clients;
using DiTakel.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace DiTakel.Web.Controllers;

[Route("ops")]
public sealed class OperationsController(DiTakelApiClient api) : Controller
{
    private SessionTicketVault.Ticket? Ticket => HttpContext.Items["DiTakel.Ticket"] as SessionTicketVault.Ticket;
    private string? Bearer => Ticket?.AccessToken;
    private Microsoft.AspNetCore.Mvc.ForbidResult Denied() => Forbid();
    private bool Role(string role)
    {
        var permission = ControllerContext.RouteData.Values["action"]?.ToString() switch
        {
            "Catalog" => "dealer.catalog.view",
            "CreateOrder" => "dealer.orders.create",
            "Orders" or "DealerOrder" => "dealer.orders.view",
            "Inbox" or "SalesOrders" or "SalesOrder" => "sales.orders.view",
            "Process" => "sales.orders.process",
            "Handoff" => "sales.orders.handoff",
            "Reject" => "sales.orders.reject",
            "Queue" or "WarehouseOrder" => "warehouse.queue.view",
            "Shipments" => "warehouse.shipments.view",
            "Pack" => "warehouse.orders.pack",
            "Ship" => "warehouse.orders.ship",
            "Deliver" => "warehouse.orders.deliver",
            _ => null
        };
        return permission is not null && User.IsInRole(role) && User.HasClaim("permission", permission) && Bearer is not null;
    }
    private Microsoft.AspNetCore.Mvc.RedirectToActionResult LoginRequired() => RedirectToAction("Login", "Auth");

    [HttpGet("catalog")]
    public async Task<IActionResult> Catalog(string? q, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (!Role("DEALER")) return Bearer is null ? LoginRequired() : Denied();
        ViewBag.ClientRequestId = Guid.NewGuid();
        ViewBag.SearchQuery = CleanQuery(q);
        var model = await api.DealerCatalogAsync(Bearer!, CleanQuery(q), PageNumber(page), PageSize(pageSize), ct);
        return model is null ? View("Unavailable") : View(model);
    }

    [HttpPost("orders")]
    public async Task<IActionResult> CreateOrder([FromForm] List<CreateLine> lines, [FromForm] Guid clientRequestId, CancellationToken ct)
    {
        if (!Role("DEALER")) return Bearer is null ? LoginRequired() : Denied();
        var items = lines.Where(x => x.Qty > 0).Select(x => new CreateOrderItem(x.ProductId, x.Qty)).ToArray();
        if (items.Length == 0 || items.Length > 20 || items.Select(x => x.ProductId).Distinct().Count() != items.Length)
        { TempData["Message"] = "Pilih 1–20 produk berbeda dengan jumlah yang valid."; return RedirectToAction(nameof(Catalog)); }
        if (clientRequestId == Guid.Empty) return BadRequest();
        var result = await api.DealerCreateOrderAsync(Bearer!, new CreateOrder(clientRequestId, items), ct);
        TempData["Message"] = result is null ? "Pesanan belum berhasil dibuat. Muat ulang dan coba lagi." : $"Pesanan {result.OrderNo} berhasil dibuat.";
        return RedirectToAction(nameof(Orders));
    }

    [HttpGet("orders")]
    public async Task<IActionResult> Orders(string? q, string? status, DateOnly? from, DateOnly? to, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (!Role("DEALER")) return Bearer is null ? LoginRequired() : Denied();
        SetOrderFilters("Pesanan Saya", q, status, from, to);
        var model = await api.DealerOrdersAsync(Bearer!, CleanQuery(q), PageNumber(page), PageSize(pageSize), status, from, to, ct);
        return model is null ? View("Unavailable") : View("Orders", model);
    }

    [HttpGet("orders/{id:long}")]
    public async Task<IActionResult> DealerOrder(long id, CancellationToken ct)
    {
        if (!Role("DEALER")) return Bearer is null ? LoginRequired() : Denied();
        var model = await api.DealerOrderDetailAsync(Bearer!, id, ct); return model is null ? NotFound() : View("OrderDetail", model);
    }

    [HttpGet("sales/inbox")]
    public async Task<IActionResult> Inbox(string? q, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (!Role("SALES_ADMIN")) return Bearer is null ? LoginRequired() : Denied();
        SetOrderFilters("Pesanan Masuk", q, null, null, null);
        var model = await api.SalesInboxAsync(Bearer!, CleanQuery(q), PageNumber(page), PageSize(pageSize), ct); return model is null ? View("Unavailable") : View("Orders", model);
    }

    [HttpGet("sales/orders")]
    public async Task<IActionResult> SalesOrders(string? q, string? status, DateOnly? from, DateOnly? to, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (!Role("SALES_ADMIN")) return Bearer is null ? LoginRequired() : Denied();
        SetOrderFilters("Kelola Pesanan", q, status, from, to);
        var model = await api.SalesOrdersAsync(Bearer!, CleanQuery(q), PageNumber(page), PageSize(pageSize), status, from, to, ct); return model is null ? View("Unavailable") : View("Orders", model);
    }

    [HttpGet("sales/orders/{id:long}")]
    public async Task<IActionResult> SalesOrder(long id, CancellationToken ct)
    {
        if (!Role("SALES_ADMIN")) return Bearer is null ? LoginRequired() : Denied();
        var model = await api.SalesOrderDetailAsync(Bearer!, id, ct); return model is null ? NotFound() : View("SalesOrder", model);
    }

    [HttpPost("sales/orders/{id:long}/process")]
    public Task<IActionResult> Process(long id, string rowVersion, CancellationToken ct) => SalesCommand(id, rowVersion, "process", ct);
    [HttpPost("sales/orders/{id:long}/handoff")]
    public Task<IActionResult> Handoff(long id, string rowVersion, CancellationToken ct) => SalesCommand(id, rowVersion, "handoff", ct);
    [HttpPost("sales/orders/{id:long}/reject")]
    public async Task<IActionResult> Reject(long id, string rowVersion, string reason, CancellationToken ct)
    {
        if (!Role("SALES_ADMIN")) return Bearer is null ? LoginRequired() : Denied();
        var result = await api.SalesRejectAsync(Bearer!, id, new Reject(rowVersion, reason), ct);
        TempData["Message"] = result is null ? "Penolakan gagal; data mungkin berubah. Muat ulang pesanan." : "Pesanan ditolak.";
        return RedirectToAction(nameof(SalesOrder), new { id });
    }
    private async Task<IActionResult> SalesCommand(long id, string rowVersion, string action, CancellationToken ct)
    {
        if (!Role("SALES_ADMIN")) return Bearer is null ? LoginRequired() : Denied();
        var body = new Command(rowVersion);
        var result = action == "process" ? await api.SalesProcessAsync(Bearer!, id, body, ct) : await api.SalesHandoffAsync(Bearer!, id, body, ct);
        TempData["Message"] = result is null ? "Aksi gagal; data mungkin berubah. Muat ulang pesanan." : "Status pesanan diperbarui.";
        return RedirectToAction(nameof(SalesOrder), new { id });
    }

    [HttpGet("warehouse/queue")]
    public async Task<IActionResult> Queue(string? q, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (!Role("WAREHOUSE")) return Bearer is null ? LoginRequired() : Denied();
        SetOrderFilters("Antrean Fulfillment", q, null, null, null);
        var model = await api.WarehouseQueueAsync(Bearer!, CleanQuery(q), PageNumber(page), PageSize(pageSize), ct); return model is null ? View("Unavailable") : View("Orders", model);
    }
    [HttpGet("warehouse/shipments")]
    public async Task<IActionResult> Shipments(string? q, string? status, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (!Role("WAREHOUSE")) return Bearer is null ? LoginRequired() : Denied();
        SetOrderFilters("Status Pengiriman", q, status, null, null);
        var model = await api.WarehouseShipmentsAsync(Bearer!, CleanQuery(q), PageNumber(page), PageSize(pageSize), status, ct); return model is null ? View("Unavailable") : View("Orders", model);
    }
    [HttpGet("warehouse/orders/{id:long}")]
    public async Task<IActionResult> WarehouseOrder(long id, CancellationToken ct)
    {
        if (!Role("WAREHOUSE")) return Bearer is null ? LoginRequired() : Denied();
        var model = await api.WarehouseOrderDetailAsync(Bearer!, id, ct); return model is null ? NotFound() : View("WarehouseOrder", model);
    }
    [HttpPost("warehouse/orders/{id:long}/pack")]
    public Task<IActionResult> Pack(long id, string rowVersion, CancellationToken ct) => WarehouseCommand(id, rowVersion, "pack", ct);
    [HttpPost("warehouse/orders/{id:long}/deliver")]
    public Task<IActionResult> Deliver(long id, string rowVersion, CancellationToken ct) => WarehouseCommand(id, rowVersion, "deliver", ct);
    [HttpPost("warehouse/orders/{id:long}/ship")]
    public async Task<IActionResult> Ship(long id, string rowVersion, string trackingNo, CancellationToken ct)
    {
        if (!Role("WAREHOUSE")) return Bearer is null ? LoginRequired() : Denied();
        var result = await api.WarehouseShipAsync(Bearer!, id, new Ship(rowVersion, trackingNo), ct);
        TempData["Message"] = result is null ? "Pengiriman gagal; pastikan resi unik dan data terbaru." : "Pesanan dikirim.";
        return RedirectToAction(nameof(WarehouseOrder), new { id });
    }
    private async Task<IActionResult> WarehouseCommand(long id, string rowVersion, string action, CancellationToken ct)
    {
        if (!Role("WAREHOUSE")) return Bearer is null ? LoginRequired() : Denied();
        var result = action == "pack" ? await api.WarehousePackAsync(Bearer!, id, new Command(rowVersion), ct) : await api.WarehouseDeliverAsync(Bearer!, id, new Command(rowVersion), ct);
        TempData["Message"] = result is null ? "Aksi gagal; data mungkin berubah. Muat ulang pesanan." : "Status pesanan diperbarui.";
        return RedirectToAction(nameof(WarehouseOrder), new { id });
    }

    private void SetOrderFilters(string title, string? q, string? status, DateOnly? from, DateOnly? to)
    {
        ViewBag.ListTitle = title;
        ViewBag.SearchQuery = CleanQuery(q);
        ViewBag.StatusFilter = status;
        ViewBag.FromDate = from?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        ViewBag.ToDate = to?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string? CleanQuery(string? q) => string.IsNullOrWhiteSpace(q) ? null : q.Trim()[..Math.Min(q.Trim().Length, 100)];
    private static int PageNumber(int page) => Math.Clamp(page, 1, 10000);
    private static int PageSize(int pageSize) => pageSize is 10 or 20 or 50 or 100 ? pageSize : 20;
}

public sealed class CreateLine { public long ProductId { get; set; } public int Qty { get; set; } }
