using System.Text.RegularExpressions;
using DiTakel.Domain.Modules.Ordering;

namespace DiTakel.Application.Modules.Fulfillment;

/// <summary>
/// The single definition of which orders the warehouse may see (docs/03: handoff onwards).
/// Lists, detail, commands and the dashboard all use it so the scope cannot drift.
/// </summary>
public static class WarehouseScope
{
    public static readonly IReadOnlyList<OrderStatus> Visible =
        [OrderStatus.ReadyForFulfillment, OrderStatus.Packing, OrderStatus.Shipped, OrderStatus.Delivered];
    public static readonly IReadOnlyList<OrderStatus> Queue = [OrderStatus.ReadyForFulfillment, OrderStatus.Packing];
    public static readonly IReadOnlyList<OrderStatus> Shipments = [OrderStatus.Shipped, OrderStatus.Delivered];

    public static bool IsVisible(OrderStatus status) => Visible.Contains(status);
}

public enum WarehouseCommand { Pack, Ship, Deliver }

public static class WarehouseTransitions
{
    public static (OrderStatus From, OrderStatus To) For(WarehouseCommand command) => command switch
    {
        WarehouseCommand.Pack => (OrderStatus.ReadyForFulfillment, OrderStatus.Packing),
        WarehouseCommand.Ship => (OrderStatus.Packing, OrderStatus.Shipped),
        WarehouseCommand.Deliver => (OrderStatus.Shipped, OrderStatus.Delivered),
        _ => throw new ArgumentOutOfRangeException(nameof(command))
    };

    /// <summary>True only when the order is in the exact source state for this command and the shared state machine allows the move.</summary>
    public static bool IsAllowed(OrderStatus current, WarehouseCommand command)
    {
        var (from, to) = For(command);
        return current == from && OrderStateMachine.CanTransition(current, to);
    }

    public static string AuditCode(WarehouseCommand command) => command switch
    {
        WarehouseCommand.Pack => "ORDER_PACKED",
        WarehouseCommand.Ship => "ORDER_SHIPPED",
        WarehouseCommand.Deliver => "ORDER_DELIVERED",
        _ => throw new ArgumentOutOfRangeException(nameof(command))
    };
}

/// <summary>Tracking number rules from spec 07 (2.3, BR-16): trim, upper-case ASCII, 8-20 letters/digits, unique.</summary>
public static partial class TrackingNumber
{
    public const int MaxLength = 24;

    public static string Normalize(string? value)
    {
        var trimmed = (value ?? "").Trim();
        // Upper-case only plain ASCII; anything else stays as-is and then fails validation,
        // so characters such as the Turkish dotless i cannot be folded into a valid number.
        return trimmed.All(char.IsAscii) ? trimmed.ToUpperInvariant() : trimmed;
    }

    public static bool IsValid(string? normalized) => normalized is not null && Pattern().IsMatch(normalized);

    [GeneratedRegex("^[A-Z0-9]{8,20}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Pattern();
}

/// <summary>Courier (spec 07 BR-16, MSG-53): required on ship, exact match to the allowlist.</summary>
public static class CourierRule
{
    public static bool IsValid(string? courier) => courier is not null && DiTakel.Contracts.V1.Warehouse.WarehouseCouriers.All.Contains(courier, StringComparer.Ordinal);
}

/// <summary>Recipient name (spec 07 FR-13.2): optional, trimmed, max 100, no control characters. Empty means none.</summary>
public static class RecipientRule
{
    public const int MaxLength = 100;

    public static bool TryNormalize(string? value, out string? normalized)
    {
        normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        return normalized is null || (normalized.Length <= MaxLength && !normalized.Any(char.IsControl));
    }
}

/// <summary>Typed ship / received times (spec 07 2.3, 2.4, MSG-61). One minute of tolerance for clock skew.</summary>
public static class ShipmentTimeRule
{
    public static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(1);

    /// <summary>Ship time: not in the future and not before the order existed.</summary>
    public static bool IsValidShipTime(DateTime shippedUtc, DateTime nowUtc, DateTime orderCreatedUtc) =>
        shippedUtc <= nowUtc + Tolerance && shippedUtc >= orderCreatedUtc;

    /// <summary>Received time: on or after the ship time and not in the future.</summary>
    public static bool IsValidReceivedTime(DateTime receivedUtc, DateTime shippedUtc, DateTime nowUtc) =>
        receivedUtc >= shippedUtc && receivedUtc <= nowUtc + Tolerance;

    /// <summary>datetime2(3): keep millisecond precision.</summary>
    public static DateTime ToStorage(DateTimeOffset value)
    {
        var utc = value.UtcDateTime;
        return new DateTime(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Utc);
    }
}

/// <summary>WIB calendar day (UTC+7, no DST) as a UTC range, for "diterima hari ini".</summary>
public static class WibDay
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(7);

    public static (DateTime FromUtc, DateTime ToUtc) Of(DateTime nowUtc)
    {
        var startWib = (nowUtc + Offset).Date;
        var fromUtc = DateTime.SpecifyKind(startWib - Offset, DateTimeKind.Utc);
        return (fromUtc, fromUtc.AddDays(1));
    }
}

/// <summary>Row version on the wire is base64 of exactly 8 bytes (docs/05).</summary>
public static class RowVersionCodec
{
    public static bool TryDecode(string? value, out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrEmpty(value) || value.Length != 12) return false;
        try { bytes = Convert.FromBase64String(value); }
        catch (FormatException) { return false; }
        return bytes.Length == 8;
    }

    public static string Encode(byte[] bytes) => Convert.ToBase64String(bytes);
}

/// <summary>Canonical wire names for statuses (OpenAPI enum / SQL CHECK).</summary>
public static class WireStatus
{
    public static string ToWire(OrderStatus status) => status switch
    {
        OrderStatus.Submitted => "SUBMITTED",
        OrderStatus.Processing => "PROCESSING",
        OrderStatus.ReadyForFulfillment => "READY_FOR_FULFILLMENT",
        OrderStatus.Packing => "PACKING",
        OrderStatus.Shipped => "SHIPPED",
        OrderStatus.Delivered => "DELIVERED",
        OrderStatus.Rejected => "REJECTED",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    public static bool TryParseQueueFilter(string? value, out OrderStatus? status)
    {
        status = null;
        if (string.IsNullOrEmpty(value)) return true;
        status = value switch { "READY_FOR_FULFILLMENT" => OrderStatus.ReadyForFulfillment, "PACKING" => OrderStatus.Packing, _ => null };
        return status is not null;
    }

    public static bool TryParseShipmentFilter(string? value, out OrderStatus? status)
    {
        status = null;
        if (string.IsNullOrEmpty(value)) return true;
        status = value switch { "SHIPPED" => OrderStatus.Shipped, "DELIVERED" => OrderStatus.Delivered, _ => null };
        return status is not null;
    }
}
