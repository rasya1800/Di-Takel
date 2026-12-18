using System.Globalization;
using System.Text.RegularExpressions;
using DiTakel.Api.Security;
using DiTakel.Application.Modules.Identity;
using DiTakel.Contracts.V1.Common;
using DiTakel.Domain.Modules.Audit;
using DomainShipment = DiTakel.Domain.Modules.Logistics.Shipment;
using DiTakel.Domain.Modules.Ordering;
using DiTakel.Domain.Modules.Ordering.Entities;
using DiTakel.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace DiTakel.Api.Modules.Operations;

[ApiController, Route("api/v1"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OperationsController(DiTakelDbContext db, ICurrentActor current) : ControllerBase
{
    private static readonly Regex TrackingPattern = new("^SIM-[A-Z0-9]{6,20}$", RegexOptions.CultureInvariant);
    private static string Status(OrderStatus value) => value switch
    {
        OrderStatus.Submitted => "SUBMITTED", OrderStatus.Processing => "PROCESSING", OrderStatus.ReadyForFulfillment => "READY_FOR_FULFILLMENT",
        OrderStatus.Packing => "PACKING", OrderStatus.Shipped => "SHIPPED", OrderStatus.Delivered => "DELIVERED",
        OrderStatus.Rejected => "REJECTED", _ => "UNKNOWN"
    };
    private static Problem Error(string title, int status, string code, string trace) => new("about:blank", title, status, code, trace);
    private Microsoft.AspNetCore.Mvc.NotFoundObjectResult Missing() => NotFound(Error("Tidak ditemukan", 404, "NOT_FOUND", HttpContext.TraceIdentifier));
    private Microsoft.AspNetCore.Mvc.ObjectResult Conflict(string code = "INVALID_TRANSITION") => StatusCode(409, Error("Pesanan berubah atau transisi tidak valid", 409, code, HttpContext.TraceIdentifier));
    private static bool VersionMatches(SalesOrder order, string encoded) =>
        Convert.TryFromBase64String(encoded, new byte[8], out var written) && written == 8 &&
        System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(order.RowVersion, Convert.FromBase64String(encoded));
    private IQueryable<SalesOrder> Scope(IQueryable<SalesOrder> q, bool dealerOnly = false) => current.Role == "DEALER" || dealerOnly
        ? q.Where(x => x.DealerId == current.DealerId) : q;

    [Authorize(Policy = "DealerCatalog"), HttpGet("dealer/catalog")]
    public async Task<IActionResult> Catalog([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (!ValidPage(page, pageSize) || (q?.Length ?? 0) > 100) return BadRequest(Error("Permintaan tidak valid", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier));
        var products = db.Products.AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(q)) { var term = q.Trim(); products = products.Where(x => x.ProductName.Contains(term) || x.ProductCode.Contains(term)); }
        var count = await products.LongCountAsync(ct);
        var items = await products.OrderBy(x => x.ProductName).ThenBy(x => x.ProductId).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new Product(x.ProductId, x.ProductCode, x.ProductName, x.Unit, x.Description)).ToListAsync(ct);
        return Ok(new ProductPage(items, page, pageSize, count));
    }

    [Authorize(Policy = "DealerCreateOrder"), HttpPost("dealer/orders")]
    public async Task<IActionResult> CreateOrder([FromBody] CreateOrder request, CancellationToken ct)
    {
        var dealerId = current.RequireDealerId();
        if (request.Items.Count is < 1 or > 20 || request.Items.Select(x => x.ProductId).Distinct().Count() != request.Items.Count || request.Items.Any(x => x.Qty is < 1 or > 999))
            return BadRequest(Error("Rincian pesanan tidak valid", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier));
        var dealer = await db.Dealers.SingleOrDefaultAsync(x => x.DealerId == dealerId && x.IsActive, ct);
        if (dealer is null) return Missing();
        var existing = await db.Orders.Include(x => x.Items).SingleOrDefaultAsync(x => x.DealerId == dealerId && x.ClientRequestId == request.ClientRequestId, ct);
        if (existing is not null)
        {
            var same = existing.Items.OrderBy(x => x.ProductId).Select(x => (x.ProductId, x.Qty)).SequenceEqual(request.Items.OrderBy(x => x.ProductId).Select(x => (x.ProductId, x.Qty)));
            return same ? Ok(new OrderCreated(existing.OrderId, existing.OrderNo, Status(existing.Status), existing.TotalQty, existing.CreatedUtc)) : Conflict("IDEMPOTENCY_CONFLICT");
        }
        var ids = request.Items.Select(x => x.ProductId).ToArray();
        var products = await db.Products.Where(x => ids.Contains(x.ProductId) && x.IsActive).ToDictionaryAsync(x => x.ProductId, ct);
        if (products.Count != ids.Length) return BadRequest(Error("Produk tidak tersedia", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier));
        var now = DateTime.UtcNow; var total = request.Items.Sum(x => x.Qty);
        if (total > 19980) return BadRequest(Error("Jumlah pesanan melebihi batas", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier));
        var order = new SalesOrder { OrderNo = "DT-" + Guid.NewGuid().ToString("N").ToUpperInvariant(), DealerId = dealerId, CreatedByUserId = current.UserId,
            ClientRequestId = request.ClientRequestId, Status = OrderStatus.Submitted, ShippingAddress = dealer.Address, TotalQty = total, CreatedUtc = now, UpdatedUtc = now,
            Items = request.Items.Select(i => { var p = products[i.ProductId]; return new SalesOrderItem { ProductId = p.ProductId, ProductCodeSnapshot = p.ProductCode, ProductNameSnapshot = p.ProductName, UnitSnapshot = p.Unit, Qty = i.Qty }; }).ToList(),
            History = [new OrderHistory { ToStatus = OrderStatus.Submitted, ChangedByUserId = current.UserId, ChangedUtc = now }] };
        db.Orders.Add(order);
        db.AuditEvents.Add(Audit("ORDER_CREATE", order.OrderNo));
        await db.SaveChangesAsync(ct);
        return Created($"/api/v1/dealer/orders/{order.OrderId}", new OrderCreated(order.OrderId, order.OrderNo, "SUBMITTED", total, now));
    }

    [Authorize(Policy = "DealerOrders"), HttpGet("dealer/orders")]
    public Task<IActionResult> DealerOrders([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? status = null, [FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null, CancellationToken ct = default) => ListOrders(Scope(db.Orders.AsNoTracking()), q, page, pageSize, status, from, to, ct);

    [Authorize(Policy = "DealerOrders"), HttpGet("dealer/orders/{id:long}")]
    public async Task<IActionResult> DealerOrder(long id, CancellationToken ct) => await DetailQuery(Scope(db.Orders.AsNoTracking()).Where(x => x.OrderId == id), ct);

    [Authorize(Policy = "DealerOrders"), HttpGet("dealer/orders/{id:long}/tracking")]
    public async Task<IActionResult> DealerTracking(long id, CancellationToken ct)
    {
        var result = await TrackingFor(Scope(db.Orders.AsNoTracking()).Where(x => x.OrderId == id), ct);
        return result is null ? Missing() : Ok(result);
    }

    [Authorize(Policy = "SalesOrdersView"), HttpGet("sales/inbox")]
    public Task<IActionResult> SalesInbox([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        ListOrders(db.Orders.AsNoTracking().Where(x => x.Status == OrderStatus.Submitted), q, page, pageSize, null, null, null, ct, oldestFirst: true);

    [Authorize(Policy = "SalesOrdersView"), HttpGet("sales/orders")]
    public Task<IActionResult> SalesOrders([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? status = null, [FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null, CancellationToken ct = default) => ListOrders(db.Orders.AsNoTracking(), q, page, pageSize, status, from, to, ct);

    [Authorize(Policy = "SalesOrdersView"), HttpGet("sales/orders/{id:long}")]
    public async Task<IActionResult> SalesOrder(long id, CancellationToken ct) => await DetailQuery(db.Orders.AsNoTracking().Where(x => x.OrderId == id), ct);

    [Authorize(Policy = "SalesOrdersProcess"), HttpPost("sales/orders/{id:long}/process")]
    public Task<IActionResult> Process(long id, [FromBody] Command body, CancellationToken ct) => Transition(id, body.RowVersion, OrderStatus.Submitted, OrderStatus.Processing, "ORDER_PROCESS", null, ct);
    [Authorize(Policy = "SalesOrdersHandoff"), HttpPost("sales/orders/{id:long}/handoff")]
    public Task<IActionResult> Handoff(long id, [FromBody] Command body, CancellationToken ct) => Transition(id, body.RowVersion, OrderStatus.Processing, OrderStatus.ReadyForFulfillment, "ORDER_HANDOFF", null, ct);
    [Authorize(Policy = "SalesOrdersReject"), HttpPost("sales/orders/{id:long}/reject")]
    public async Task<IActionResult> Reject(long id, [FromBody] Reject body, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.OrderId == id, ct); if (order is null) return Missing();
        if (!VersionMatches(order, body.RowVersion)) return Conflict("STALE_VERSION");
        if (order.Status is not (OrderStatus.Submitted or OrderStatus.Processing)) return Conflict();
        return await SetStatus(order, OrderStatus.Rejected, "ORDER_REJECT", body.Reason.Trim(), ct);
    }

    private static bool ValidPage(int page, int size) => page is >= 1 and <= 10000 && size is >= 1 and <= 100;
    private static OrderSummary Summary(SalesOrder x) => new(x.OrderId, x.OrderNo, Status(x.Status), x.TotalQty, x.CreatedUtc, x.UpdatedUtc, Convert.ToBase64String(x.RowVersion));
    private AuditEvent Audit(string code, string resource) => new() { ActorUserId = current.UserId, EventCode = code, ResourceType = "ORDER", ResourceId = resource, Outcome = "SUCCESS", CorrelationId = HttpContext.TraceIdentifier, CreatedUtc = DateTime.UtcNow };
    private async Task<IActionResult> Transition(long id, string rv, OrderStatus from, OrderStatus to, string eventCode, string? note, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.OrderId == id, ct); if (order is null) return Missing();
        if (!VersionMatches(order, rv)) return Conflict("STALE_VERSION"); if (order.Status != from) return Conflict();
        return await SetStatus(order, to, eventCode, note, ct);
    }
    private async Task<IActionResult> SetStatus(SalesOrder order, OrderStatus to, string eventCode, string? note, CancellationToken ct)
    {
        if (!OrderStateMachine.CanTransition(order.Status, to)) return Conflict();
        var from = order.Status; order.Status = to; order.UpdatedUtc = DateTime.UtcNow;
        db.OrderHistory.Add(new OrderHistory { OrderId = order.OrderId, FromStatus = from, ToStatus = to, ChangedByUserId = current.UserId, Note = note, ChangedUtc = order.UpdatedUtc });
        db.AuditEvents.Add(Audit(eventCode, order.OrderNo));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict("STALE_VERSION"); }
        catch (DbUpdateException ex) when (ex.GetBaseException() is SqlException { Number: 2601 or 2627 } && db.ChangeTracker.Entries<DomainShipment>().Any(e => e.State == EntityState.Added))
        { db.ChangeTracker.Clear(); return Conflict("DUPLICATE_TRACKING"); }
        return await DetailQuery(db.Orders.AsNoTracking().Where(x => x.OrderId == order.OrderId), ct);
    }
    private async Task<IActionResult> ListOrders(IQueryable<SalesOrder> q, string? term, int page, int pageSize, string? status, DateOnly? from, DateOnly? to, CancellationToken ct, bool oldestFirst = false)
    {
        if (!ValidPage(page, pageSize) || (term?.Length ?? 0) > 100 || (status is not null && !Enum.TryParse<OrderStatus>(ToEnum(status), out _)) || from > to || (from is not null && to is not null && to.Value.DayNumber - from.Value.DayNumber > 366))
            return BadRequest(Error("Permintaan tidak valid", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier));
        if (status is not null && Enum.TryParse<OrderStatus>(ToEnum(status), out var s)) q = q.Where(x => x.Status == s);
        if (from is not null) q = q.Where(x => x.CreatedUtc >= from.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7));
        if (to is not null) q = q.Where(x => x.CreatedUtc < to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7));
        if (!string.IsNullOrWhiteSpace(term)) { var t = term.Trim(); q = q.Where(x => x.OrderNo.Contains(t) || db.Dealers.Any(d => d.DealerId == x.DealerId && d.Name.Contains(t))); }
        var total = await q.LongCountAsync(ct); var sorted = oldestFirst ? q.OrderBy(x => x.CreatedUtc).ThenBy(x => x.OrderId) : q.OrderByDescending(x => x.CreatedUtc).ThenByDescending(x => x.OrderId); var rows = await sorted.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct); var items = rows.Select(Summary).ToList();
        return Ok(new OrderPage(items, page, pageSize, total));
    }
    private async Task<IActionResult> DetailQuery(IQueryable<SalesOrder> q, CancellationToken ct)
    {
        var order = await q.Include(x => x.Items).SingleOrDefaultAsync(ct); if (order is null) return Missing();
        var dealer = await db.Dealers.AsNoTracking().SingleAsync(x => x.DealerId == order.DealerId, ct);
        var history = await db.OrderHistory.AsNoTracking().Where(x => x.OrderId == order.OrderId).OrderBy(x => x.HistoryId).Select(x => new History(x.FromStatus == null ? null : Status(x.FromStatus.Value), Status(x.ToStatus), x.ChangedUtc, x.Note, null)).ToListAsync(ct);
        var shipment = await db.Shipments.AsNoTracking().SingleOrDefaultAsync(x => x.OrderId == order.OrderId, ct);
        var tracking = new Tracking(order.OrderId, order.OrderNo, Status(order.Status), shipment is null ? null : new Shipment(shipment.TrackingNo, shipment.ShippedUtc, shipment.DeliveredUtc), history);
        var body = new OrderDetail(order.OrderId, order.OrderNo, Status(order.Status), order.TotalQty, order.CreatedUtc, order.UpdatedUtc, Convert.ToBase64String(order.RowVersion), dealer.Code, dealer.Name,
            order.ShippingAddress, order.Items.Select(x => new OrderItem(x.ProductId, x.ProductCodeSnapshot, x.ProductNameSnapshot, x.UnitSnapshot, x.Qty)).ToList(), tracking);
        return Ok(body);
    }
    private async Task<Tracking?> TrackingFor(IQueryable<SalesOrder> q, CancellationToken ct)
    {
        var order = await q.SingleOrDefaultAsync(ct); if (order is null) return null;
        var hist = await db.OrderHistory.AsNoTracking().Where(x => x.OrderId == order.OrderId).OrderBy(x => x.HistoryId).Select(x => new History(x.FromStatus == null ? null : Status(x.FromStatus.Value), Status(x.ToStatus), x.ChangedUtc, x.Note, null)).ToListAsync(ct);
        var shipment = await db.Shipments.AsNoTracking().SingleOrDefaultAsync(x => x.OrderId == order.OrderId, ct);
        return new Tracking(order.OrderId, order.OrderNo, Status(order.Status), shipment is null ? null : new Shipment(shipment.TrackingNo, shipment.ShippedUtc, shipment.DeliveredUtc), hist);
    }
    private static string ToEnum(string status) => status switch { "SUBMITTED" => "Submitted", "PROCESSING" => "Processing", "READY_FOR_FULFILLMENT" => "ReadyForFulfillment", "PACKING" => "Packing", "SHIPPED" => "Shipped", "DELIVERED" => "Delivered", "REJECTED" => "Rejected", _ => "!" };
}
