using DiTakel.Application.Modules.Fulfillment;
using DiTakel.Application.Modules.Tracking;
using DiTakel.Contracts.V1.Common;
using DiTakel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DiTakel.Infrastructure.Modules.Tracking;

/// <inheritdoc />
public sealed class TrackingProjection(DiTakelDbContext db) : ITrackingProjection
{
    public async Task<Contracts.V1.Common.Tracking?> ForOrderAsync(long orderId, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().Where(o => o.OrderId == orderId)
            .Select(o => new { o.OrderId, o.OrderNo, o.Status }).SingleOrDefaultAsync(ct);
        if (order is null) return null;

        var shipment = await db.Shipments.AsNoTracking().Where(s => s.OrderId == orderId)
            .Select(s => new { s.TrackingNo, s.ShippedUtc, s.DeliveredUtc, s.Courier, s.RecipientName }).SingleOrDefaultAsync(ct);
        var history = await db.OrderHistory.AsNoTracking().Where(h => h.OrderId == orderId).OrderBy(h => h.ChangedUtc).ThenBy(h => h.HistoryId)
            .Select(h => new { h.FromStatus, h.ToStatus, h.ChangedUtc, h.Note,
                Role = db.Users.Where(u => u.UserId == h.ChangedByUserId).Select(u => u.RoleCode).FirstOrDefault() }).ToListAsync(ct);

        return new Contracts.V1.Common.Tracking(order.OrderId, order.OrderNo, WireStatus.ToWire(order.Status),
            shipment is null ? null : new Shipment(shipment.TrackingNo, Utc(shipment.ShippedUtc), shipment.DeliveredUtc is { } d ? Utc(d) : null, shipment.Courier, shipment.RecipientName),
            history.Select(h => new History(h.FromStatus is { } f ? WireStatus.ToWire(f) : null, WireStatus.ToWire(h.ToStatus), Utc(h.ChangedUtc), h.Note, RoleLabel(h.Role))).ToList());
    }

    private static string? RoleLabel(string? roleCode) => roleCode switch
    {
        "DEALER" => "Dealer",
        "SALES_ADMIN" => "Admin Penjualan",
        "WAREHOUSE" => "Petugas Gudang",
        _ => null
    };

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
