using DiTakel.Contracts.V1.Common;
using DiTakel.Contracts.V1.Warehouse;
using DiTakel.Domain.Modules.Ordering;
using DashboardContract = DiTakel.Contracts.V1.Common.Dashboard;

namespace DiTakel.Application.Modules.Fulfillment;

public enum WarehouseOutcome { Ok, NotFound, StaleVersion, InvalidTransition, DuplicateTracking, InvalidTracking, InvalidCourier, InvalidRecipient, InvalidShipTime, InvalidReceivedTime }

public sealed record WarehouseResult(WarehouseOutcome Outcome, OrderDetail? Order = null)
{
    public static WarehouseResult Fail(WarehouseOutcome outcome) => new(outcome);
}

/// <summary>Who performs a command and how it is correlated. Taken from the verified API session, never from the request body.</summary>
public sealed record WarehouseActor(long UserId, string CorrelationId);

/// <summary>Warehouse use cases (T08). Every method applies <see cref="WarehouseScope"/>; out-of-scope ids behave exactly like missing ids.</summary>
public interface IWarehouseOrders
{
    Task<WarehouseOrderPage> QueueAsync(string? q, int page, int pageSize, OrderStatus? status, CancellationToken ct);
    Task<WarehouseOrderPage> ShipmentsAsync(string? q, int page, int pageSize, OrderStatus? status, CancellationToken ct);
    Task<OrderDetail?> DetailAsync(long orderId, CancellationToken ct);
    Task<WarehouseResult> PackAsync(long orderId, byte[] rowVersion, WarehouseActor actor, CancellationToken ct);
    Task<WarehouseResult> ShipAsync(long orderId, byte[] rowVersion, string trackingNo, string? courier, DateTimeOffset? shippedAt, WarehouseActor actor, CancellationToken ct);
    Task<WarehouseResult> DeliverAsync(long orderId, byte[] rowVersion, string? recipientName, DateTimeOffset? deliveredAt, WarehouseActor actor, CancellationToken ct);

    /// <summary>Records a refused attempt by a non-warehouse role to use a warehouse operation (spec 07 BR-15, checklist 4.2; SEC-17).</summary>
    Task AuditAccessDeniedAsync(WarehouseActor actor, string operation, string? resourceId, CancellationToken ct);

    /// <summary>Warehouse part of T09: counts per warehouse status and 10 most recent orders, same scope as the lists.
    /// Served by the shared GET /dashboard for the WAREHOUSE role.</summary>
    Task<DashboardContract> DashboardAsync(CancellationToken ct);
}
