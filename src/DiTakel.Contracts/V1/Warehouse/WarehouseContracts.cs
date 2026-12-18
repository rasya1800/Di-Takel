using System.ComponentModel.DataAnnotations;

namespace DiTakel.Contracts.V1.Warehouse;

/// <summary>Body of WarehouseDeliver (T08 / spec 07 FR-13.2). Replaces Command for this operation; a body with only rowVersion is still valid.
/// DeliveredAt = typed received time (spec 07 2.4): on or after the ship time and not in the future; null means now.</summary>
public sealed record Deliver(
    [Required, RegularExpression("^[A-Za-z0-9+/]{11}=$")] string RowVersion,
    [MaxLength(100)] string? RecipientName = null,
    DateTimeOffset? DeliveredAt = null);

/// <summary>One row of WarehouseQueue / WarehouseShipments (spec 07 2.2 and 2.4 columns). Superset of OrderSummary's fields.</summary>
public sealed record WarehouseOrderRow(long OrderId, string OrderNo, string Status, int TotalQty, DateTimeOffset CreatedUtc, DateTimeOffset UpdatedUtc,
    string RowVersion, string DealerName, DateTimeOffset? ConfirmedUtc, int ItemCount, string? Courier, string? TrackingNo,
    DateTimeOffset? ShippedUtc, DateTimeOffset? DeliveredUtc);

/// <summary>Page of warehouse rows. Same paging fields as OrderPage.</summary>
public sealed record WarehouseOrderPage(IReadOnlyList<WarehouseOrderRow> Items, int Page, int PageSize, long TotalCount);

/// <summary>Allowed simulated couriers (spec 07 MSG-53). Fictional names only.</summary>
public static class WarehouseCouriers
{
    public static readonly IReadOnlyList<string> All = ["Kurir Simulasi A", "Kurir Simulasi B", "Kurir Simulasi C"];
}
