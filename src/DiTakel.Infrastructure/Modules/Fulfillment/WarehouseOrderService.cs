using DiTakel.Application.Modules.Fulfillment;
using DiTakel.Application.Modules.Tracking;
using DiTakel.Contracts.V1.Common;
using DiTakel.Contracts.V1.Warehouse;
using DiTakel.Domain.Modules.Audit;
using DiTakel.Domain.Modules.Ordering;
using DiTakel.Domain.Modules.Ordering.Entities;
using DiTakel.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainShipment = DiTakel.Domain.Modules.Logistics.Shipment;
using DashboardContract = DiTakel.Contracts.V1.Common.Dashboard;

namespace DiTakel.Infrastructure.Modules.Fulfillment;

public sealed partial class WarehouseOrderService(DiTakelDbContext db, ITrackingProjection tracking, ILogger<WarehouseOrderService> logger,
    TimeProvider? clock = null) : IWarehouseOrders
{
    private const string DeniedEventCode = "WAREHOUSE_COMMAND_DENIED";
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <summary>Queue: READY_FOR_FULFILLMENT + PACKING (optionally one of them), oldest confirmation first (spec 07 2.2, FR-11.1).</summary>
    public Task<WarehouseOrderPage> QueueAsync(string? q, int page, int pageSize, OrderStatus? status, CancellationToken ct)
    {
        var query = status switch
        {
            OrderStatus.ReadyForFulfillment => db.Orders.Where(o => o.Status == OrderStatus.ReadyForFulfillment),
            OrderStatus.Packing => db.Orders.Where(o => o.Status == OrderStatus.Packing),
            null => db.Orders.Where(o => o.Status == OrderStatus.ReadyForFulfillment || o.Status == OrderStatus.Packing),
            _ => throw new ArgumentOutOfRangeException(nameof(status), "Only READY_FOR_FULFILLMENT or PACKING are valid queue filters.")
        };
        query = ApplySearch(query.AsNoTracking(), q);
        var ordered = query
            .OrderBy(o => db.OrderHistory.Where(h => h.OrderId == o.OrderId && h.ToStatus == OrderStatus.ReadyForFulfillment).Max(h => (DateTime?)h.ChangedUtc))
            .ThenBy(o => o.OrderId);
        return RowsAsync(query, ordered, page, pageSize, ct);
    }

    /// <summary>Shipments: SHIPPED + DELIVERED (optionally one), search by order or tracking number (spec 07 2.4, FR-13.1), newest ship time first.</summary>
    public Task<WarehouseOrderPage> ShipmentsAsync(string? q, int page, int pageSize, OrderStatus? status, CancellationToken ct)
    {
        var query = status switch
        {
            OrderStatus.Shipped => db.Orders.Where(o => o.Status == OrderStatus.Shipped),
            OrderStatus.Delivered => db.Orders.Where(o => o.Status == OrderStatus.Delivered),
            null => db.Orders.Where(o => o.Status == OrderStatus.Shipped || o.Status == OrderStatus.Delivered),
            _ => throw new ArgumentOutOfRangeException(nameof(status), "Only SHIPPED or DELIVERED are valid shipment filters.")
        };
        var term = q?.Trim();
        query = query.AsNoTracking();
        if (!string.IsNullOrEmpty(term))
            query = query.Where(o => o.OrderNo.Contains(term) || db.Shipments.Any(s => s.OrderId == o.OrderId && s.TrackingNo.Contains(term)));
        var ordered = query
            .OrderByDescending(o => db.Shipments.Where(s => s.OrderId == o.OrderId).Select(s => (DateTime?)s.ShippedUtc).FirstOrDefault())
            .ThenByDescending(o => o.OrderId);
        return RowsAsync(query, ordered, page, pageSize, ct);
    }

    public async Task<OrderDetail?> DetailAsync(long orderId, CancellationToken ct)
    {
        var row = await (from o in InScope(db.Orders.AsNoTracking())
                         join d in db.Dealers.AsNoTracking() on o.DealerId equals d.DealerId
                         where o.OrderId == orderId
                         select new { o.OrderId, o.OrderNo, o.Status, o.TotalQty, o.CreatedUtc, o.UpdatedUtc, o.RowVersion,
                             DealerCode = d.Code, DealerName = d.Name, o.ShippingAddress }).SingleOrDefaultAsync(ct);
        if (row is null) return null;
        var items = await db.OrderItems.AsNoTracking().Where(i => i.OrderId == orderId).OrderBy(i => i.OrderItemId)
            .Select(i => new OrderItem(i.ProductId, i.ProductCodeSnapshot, i.ProductNameSnapshot, i.UnitSnapshot, i.Qty)).ToListAsync(ct);
        var track = await tracking.ForOrderAsync(orderId, ct);
        return new OrderDetail(row.OrderId, row.OrderNo, WireStatus.ToWire(row.Status), row.TotalQty, Utc(row.CreatedUtc), Utc(row.UpdatedUtc),
            RowVersionCodec.Encode(row.RowVersion), row.DealerCode, row.DealerName, row.ShippingAddress, items, track);
    }

    public Task<WarehouseResult> PackAsync(long orderId, byte[] rowVersion, WarehouseActor actor, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rowVersion);
        ArgumentNullException.ThrowIfNull(actor);
        return RunAsync(orderId, rowVersion, WarehouseCommand.Pack, actor, null, ct);
    }

    public Task<WarehouseResult> ShipAsync(long orderId, byte[] rowVersion, string trackingNo, string? courier, DateTimeOffset? shippedAt, WarehouseActor actor, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rowVersion);
        ArgumentNullException.ThrowIfNull(actor);
        var normalized = TrackingNumber.Normalize(trackingNo);
        return RunAsync(orderId, rowVersion, WarehouseCommand.Ship, actor, async (order, now) =>
        {
            if (!TrackingNumber.IsValid(normalized)) return (WarehouseOutcome.InvalidTracking, null, null);
            if (!CourierRule.IsValid(courier)) return (WarehouseOutcome.InvalidCourier, null, null);
            var shippedUtc = shippedAt is { } typed ? ShipmentTimeRule.ToStorage(typed) : now;
            if (!ShipmentTimeRule.IsValidShipTime(shippedUtc, now, order.CreatedUtc)) return (WarehouseOutcome.InvalidShipTime, null, null);
            // Early, friendly check; the unique index UX_logistics_Shipments_TrackingNo is the real guarantee.
            if (await db.Shipments.AnyAsync(s => s.TrackingNo == normalized, ct)) return (WarehouseOutcome.DuplicateTracking, null, null);
            db.Shipments.Add(new DomainShipment { OrderId = order.OrderId, TrackingNo = normalized, Courier = courier, ShippedByUserId = actor.UserId,
                ShippedUtc = shippedUtc, ShipmentRecordedUtc = now });
            // BR-19: the ship history row carries courier and tracking number (visible in the order timeline).
            return (null, "trackingNo=" + normalized + ";courier=" + courier, courier + " Â· resi " + normalized);
        }, ct);
    }

    public Task<WarehouseResult> DeliverAsync(long orderId, byte[] rowVersion, string? recipientName, DateTimeOffset? deliveredAt, WarehouseActor actor, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rowVersion);
        ArgumentNullException.ThrowIfNull(actor);
        var recipientOk = RecipientRule.TryNormalize(recipientName, out var recipient);
        return RunAsync(orderId, rowVersion, WarehouseCommand.Deliver, actor, async (order, now) =>
        {
            var shipment = await db.Shipments.SingleOrDefaultAsync(s => s.OrderId == order.OrderId, ct);
            if (shipment is null || shipment.DeliveredUtc is not null) return (WarehouseOutcome.InvalidTransition, null, null);
            if (!recipientOk) return (WarehouseOutcome.InvalidRecipient, null, null);
            var receivedUtc = deliveredAt is { } typed ? ShipmentTimeRule.ToStorage(typed) : (now < shipment.ShippedUtc ? shipment.ShippedUtc : now);
            if (!ShipmentTimeRule.IsValidReceivedTime(receivedUtc, shipment.ShippedUtc, now)) return (WarehouseOutcome.InvalidReceivedTime, null, null);
            shipment.RecipientName = recipient;
            shipment.DeliveredByUserId = actor.UserId;
            shipment.DeliveredUtc = receivedUtc;
            shipment.DeliveryRecordedUtc = now;
            return (null, "trackingNo=" + shipment.TrackingNo, null);
        }, ct);
    }

    public async Task<DashboardContract> DashboardAsync(CancellationToken ct)
    {
        var counts = await InScope(db.Orders.AsNoTracking()).GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var statusCounts = WarehouseScope.Visible
            .Select(s => new StatusCount(WireStatus.ToWire(s), counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0)).ToList();
        var recent = await InScope(db.Orders.AsNoTracking()).OrderByDescending(o => o.CreatedUtc).ThenByDescending(o => o.OrderId).Take(10)
            .Select(o => new { o.OrderId, o.OrderNo, o.Status, o.TotalQty, o.CreatedUtc, o.UpdatedUtc, o.RowVersion }).ToListAsync(ct);
        var (fromUtc, toUtc) = WibDay.Of(Now());
        var deliveredToday = await (from sh in db.Shipments.AsNoTracking()
                                    join o in db.Orders.AsNoTracking() on sh.OrderId equals o.OrderId
                                    where o.Status == OrderStatus.Delivered && sh.DeliveredUtc >= fromUtc && sh.DeliveredUtc < toUtc
                                    select sh.ShipmentId).CountAsync(ct);
        return new DashboardContract("WAREHOUSE", statusCounts, recent.Select(o => Summary(o.OrderId, o.OrderNo, o.Status, o.TotalQty, o.CreatedUtc, o.UpdatedUtc, o.RowVersion)).ToList(),
            deliveredToday);
    }

    /// <param name="apply">Command-specific work after scope, version and state checks pass. Returns a failure, or null plus an audit detail.</param>
    private async Task<WarehouseResult> RunAsync(long orderId, byte[] rowVersion, WarehouseCommand command, WarehouseActor actor,
        Func<SalesOrder, DateTime, Task<(WarehouseOutcome? Failure, string? Detail, string? Note)>>? apply, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rowVersion);
        ArgumentNullException.ThrowIfNull(actor);
        var now = Now();
        WarehouseOutcome? failure = null;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var order = await InScope(db.Orders).SingleOrDefaultAsync(o => o.OrderId == orderId, ct);
            string? detail = null, note = null;
            if (order is null) failure = WarehouseOutcome.NotFound;
            else if (!order.RowVersion.AsSpan().SequenceEqual(rowVersion)) failure = WarehouseOutcome.StaleVersion;
            else if (!WarehouseTransitions.IsAllowed(order.Status, command)) failure = WarehouseOutcome.InvalidTransition;
            else if (apply is not null) (failure, detail, note) = await apply(order, now);

            if (failure is null && order is not null)
            {
                var (from, to) = WarehouseTransitions.For(command);
                // The UPDATE carries WHERE RowVersion = supplied value, so a parallel change loses with a concurrency error.
                db.Entry(order).Property(o => o.RowVersion).OriginalValue = rowVersion;
                order.Status = to;
                order.UpdatedUtc = now;
                db.OrderHistory.Add(new OrderHistory { OrderId = order.OrderId, FromStatus = from, ToStatus = to, ChangedByUserId = actor.UserId, ChangedUtc = now, Note = note });
                db.AuditEvents.Add(Audit(actor, WarehouseTransitions.AuditCode(command), orderId, "SUCCESS", now, detail));
                try
                {
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                }
                catch (DbUpdateConcurrencyException) { failure = WarehouseOutcome.StaleVersion; }
                catch (DbUpdateException ex) when (IsDuplicateTracking(ex)) { failure = WarehouseOutcome.DuplicateTracking; }
            }

            if (failure is not null) await tx.RollbackAsync(CancellationToken.None);
        }

        if (failure is { } outcome)
        {
            await AuditDeniedAsync(actor, command, orderId, outcome, now);
            return WarehouseResult.Fail(outcome);
        }
        return new WarehouseResult(WarehouseOutcome.Ok, await DetailAsync(orderId, ct));
    }

    public async Task AuditAccessDeniedAsync(WarehouseActor actor, string operation, string? resourceId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(actor);
        db.ChangeTracker.Clear();
        db.AuditEvents.Add(new AuditEvent
        {
            ActorUserId = actor.UserId, EventCode = "WAREHOUSE_ACCESS_DENIED", ResourceType = "Order", ResourceId = resourceId, Outcome = "DENIED",
            CorrelationId = actor.CorrelationId.Length > 64 ? actor.CorrelationId[..64] : actor.CorrelationId, CreatedUtc = Now(),
            Detail = operation.Length > 100 ? operation[..100] : operation
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) { LogDeniedAuditFailed(logger, ex.GetType().Name); }
        finally { db.ChangeTracker.Clear(); }
    }

    /// <summary>Denied or failed attempts are audited after rollback (SEC-17, spec BR-15). An audit failure never turns a denial into success.</summary>
    private async Task AuditDeniedAsync(WarehouseActor actor, WarehouseCommand command, long orderId, WarehouseOutcome outcome, DateTime now)
    {
        db.ChangeTracker.Clear();
        db.AuditEvents.Add(Audit(actor, DeniedEventCode, orderId, "DENIED", now, $"{command}:{outcome}"));
        try { await db.SaveChangesAsync(CancellationToken.None); }
        catch (DbUpdateException ex) { LogDeniedAuditFailed(logger, ex.GetType().Name); }
        finally { db.ChangeTracker.Clear(); }
    }

    [LoggerMessage(EventId = 8101, Level = LogLevel.Warning, Message = "Warehouse denial audit write failed ({ExceptionType}).")]
    private static partial void LogDeniedAuditFailed(ILogger logger, string exceptionType);

    private static AuditEvent Audit(WarehouseActor actor, string code, long orderId, string outcome, DateTime now, string? detail) => new()
    {
        ActorUserId = actor.UserId, EventCode = code, ResourceType = "Order",
        ResourceId = orderId.ToString(System.Globalization.CultureInfo.InvariantCulture), Outcome = outcome,
        CorrelationId = actor.CorrelationId.Length > 64 ? actor.CorrelationId[..64] : actor.CorrelationId, CreatedUtc = now, Detail = detail
    };

    private static bool IsDuplicateTracking(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 } sql && sql.Message.Contains("UX_logistics_Shipments_TrackingNo", StringComparison.Ordinal);

    private static IQueryable<SalesOrder> InScope(IQueryable<SalesOrder> orders) => orders.Where(o =>
        o.Status == OrderStatus.ReadyForFulfillment || o.Status == OrderStatus.Packing || o.Status == OrderStatus.Shipped || o.Status == OrderStatus.Delivered);

    private async Task<WarehouseOrderPage> RowsAsync(IQueryable<SalesOrder> query, IOrderedQueryable<SalesOrder> ordered, int page, int pageSize, CancellationToken ct)
    {
        var total = await query.LongCountAsync(ct);
        var rows = await ordered
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(o => new
            {
                o.OrderId, o.OrderNo, o.Status, o.TotalQty, o.CreatedUtc, o.UpdatedUtc, o.RowVersion,
                DealerName = db.Dealers.Where(d => d.DealerId == o.DealerId).Select(d => d.Name).FirstOrDefault(),
                ConfirmedUtc = db.OrderHistory.Where(h => h.OrderId == o.OrderId && h.ToStatus == OrderStatus.ReadyForFulfillment).Max(h => (DateTime?)h.ChangedUtc),
                ItemCount = db.OrderItems.Count(i => i.OrderId == o.OrderId),
                Ship = db.Shipments.Where(s => s.OrderId == o.OrderId).Select(s => new { s.Courier, s.TrackingNo, s.ShippedUtc, s.DeliveredUtc }).FirstOrDefault()
            }).ToListAsync(ct);
        return new WarehouseOrderPage(rows.Select(o => new WarehouseOrderRow(o.OrderId, o.OrderNo, WireStatus.ToWire(o.Status), o.TotalQty, Utc(o.CreatedUtc), Utc(o.UpdatedUtc),
            RowVersionCodec.Encode(o.RowVersion), o.DealerName ?? "", o.ConfirmedUtc is { } c ? Utc(c) : null, o.ItemCount, o.Ship?.Courier, o.Ship?.TrackingNo,
            o.Ship is null ? null : Utc(o.Ship.ShippedUtc), o.Ship?.DeliveredUtc is { } d ? Utc(d) : null)).ToList(), page, pageSize, total);
    }

    /// <summary>Order-number search. The term goes to SQL as a parameter (EF LINQ), never concatenated (SEC-10, SR-11).</summary>
    public static IQueryable<SalesOrder> ApplySearch(IQueryable<SalesOrder> query, string? q)
    {
        var term = q?.Trim();
        return string.IsNullOrEmpty(term) ? query : query.Where(o => o.OrderNo.Contains(term));
    }

    private static OrderSummary Summary(long id, string no, OrderStatus status, int qty, DateTime created, DateTime updated, byte[] rowVersion) =>
        new(id, no, WireStatus.ToWire(status), qty, Utc(created), Utc(updated), RowVersionCodec.Encode(rowVersion));

    internal static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    // datetime2(3): keep millisecond precision so the value read back equals the value written.
    private DateTime Now()
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        return new DateTime(now.Ticks - now.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Utc);
    }
}
