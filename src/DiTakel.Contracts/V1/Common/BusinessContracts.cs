using System.ComponentModel.DataAnnotations;

namespace DiTakel.Contracts.V1.Common;

public sealed record Product(long ProductId, string ProductCode, string ProductName, string Unit, string? Description);
public sealed record CreateOrder(
    [property: NonEmptyGuid] Guid ClientRequestId,
    [property: Required, MinLength(1), MaxLength(20)] IReadOnlyList<CreateOrderItem> Items);
public sealed record CreateOrderItem(
    [property: Range(1, long.MaxValue)] long ProductId,
    [property: Range(1, 999)] int Qty);
public sealed record OrderCreated(long OrderId, string OrderNo, string Status, int TotalQty, DateTimeOffset CreatedUtc);
public sealed record OrderSummary(long OrderId, string OrderNo, string Status, int TotalQty, DateTimeOffset CreatedUtc, DateTimeOffset UpdatedUtc, string RowVersion);
public sealed record OrderItem(long ProductId, string ProductCode, string ProductName, string Unit, int Qty);
// ChangedByRole: role label of who made the change (spec 07 UAT-13 "waktu & pelaku"; docs/03: role label, never user id/phone). Optional, needs contract review.
public sealed record History(string? FromStatus, string ToStatus, DateTimeOffset ChangedUtc, string? Note, string? ChangedByRole = null);
// Courier and RecipientName: T08 / spec 07 additions (optional, so existing callers keep compiling). Needs contract review.
public sealed record Shipment(string TrackingNo, DateTimeOffset ShippedUtc, DateTimeOffset? DeliveredUtc, string? Courier = null, string? RecipientName = null);
public sealed record Tracking(long OrderId, string OrderNo, string Status, Shipment? Shipment, IReadOnlyList<History> History);
public sealed record OrderDetail(long OrderId, string OrderNo, string Status, int TotalQty, DateTimeOffset CreatedUtc, DateTimeOffset UpdatedUtc,
    string RowVersion, string DealerCode, string DealerName, string ShippingAddress, IReadOnlyList<OrderItem> Items, Tracking? Tracking);
public sealed record Command([Required, RegularExpression("^[A-Za-z0-9+/]{11}=$")] string RowVersion);
public sealed record Reject([Required, RegularExpression("^[A-Za-z0-9+/]{11}=$")] string RowVersion, [Required, MinLength(5), MaxLength(300)] string Reason);
public sealed record Ship([Required, RegularExpression("^[A-Za-z0-9+/]{11}=$")] string RowVersion, [Required, RegularExpression("^[A-Z0-9]{8,20}$")] string TrackingNo,
    [MaxLength(40)] string? Courier = null, DateTimeOffset? ShippedAt = null);
// T08 / spec 07 (2.3, BR-16): tracking 8-20 uppercase letters/digits; Courier required by the API (allowlist); ShippedAt = typed ship time,
// not in the future, null means now. Optional params keep existing callers compiling. Needs contract review.
public sealed record StatusCount(string Status, int Count);
// DeliveredToday: T08 / spec 07 2.1 "diterima hari ini" (WIB calendar day); null for roles that do not use it. Needs contract review.
public sealed record Dashboard(string Role, IReadOnlyList<StatusCount> Counts, IReadOnlyList<OrderSummary> RecentOrders, int? DeliveredToday = null);
public sealed record ProductPage(IReadOnlyList<Product> Items, int Page, int PageSize, long TotalCount);
public sealed record OrderPage(IReadOnlyList<OrderSummary> Items, int Page, int PageSize, long TotalCount);

public sealed class NonEmptyGuidAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) => value is Guid id && id != Guid.Empty;
}
