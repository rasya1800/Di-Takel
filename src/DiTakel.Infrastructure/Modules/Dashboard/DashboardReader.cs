using DiTakel.Application.Modules.Dashboard;
using DiTakel.Contracts.V1.Common;
using DiTakel.Domain.Modules.Ordering;
using DiTakel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using DashboardContract = DiTakel.Contracts.V1.Common.Dashboard;

namespace DiTakel.Infrastructure.Modules.Dashboard;

public sealed class DashboardReader(DiTakelDbContext db) : IDashboardReader
{
    private static readonly OrderStatus[] VisibleStatuses =
    [
        OrderStatus.Submitted, OrderStatus.Processing, OrderStatus.ReadyForFulfillment,
        OrderStatus.Packing, OrderStatus.Shipped, OrderStatus.Delivered, OrderStatus.Rejected
    ];

    public async Task<DashboardContract> ReadAsync(string role, long? dealerId, CancellationToken ct)
    {
        IQueryable<DiTakel.Domain.Modules.Ordering.Entities.SalesOrder> orders = db.Orders.AsNoTracking();
        if (role == "DEALER")
        {
            if (dealerId is null) return new DashboardContract(role, [], []);
            orders = orders.Where(o => o.DealerId == dealerId.Value);
        }

        var totals = await orders.GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var counts = VisibleStatuses
            .Select(status => new StatusCount(ToWire(status), totals.FirstOrDefault(x => x.Status == status)?.Count ?? 0))
            .ToList();
        var recent = await orders.OrderByDescending(o => o.CreatedUtc).ThenByDescending(o => o.OrderId).Take(10)
            .Select(o => new { o.OrderId, o.OrderNo, o.Status, o.TotalQty, o.CreatedUtc, o.UpdatedUtc, o.RowVersion })
            .ToListAsync(ct);

        return new DashboardContract(role, counts, recent.Select(o => new OrderSummary(o.OrderId, o.OrderNo, ToWire(o.Status), o.TotalQty,
            AsUtc(o.CreatedUtc), AsUtc(o.UpdatedUtc), Convert.ToBase64String(o.RowVersion))).ToList());
    }

    private static string ToWire(OrderStatus status) => status switch
    {
        OrderStatus.Submitted => "SUBMITTED",
        OrderStatus.Processing => "PROCESSING",
        OrderStatus.ReadyForFulfillment => "READY_FOR_FULFILLMENT",
        OrderStatus.Packing => "PACKING",
        OrderStatus.Shipped => "SHIPPED",
        OrderStatus.Delivered => "DELIVERED",
        OrderStatus.Rejected => "REJECTED",
        _ => "UNKNOWN"
    };

    private static DateTimeOffset AsUtc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
