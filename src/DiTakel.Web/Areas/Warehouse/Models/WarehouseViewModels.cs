using System.Globalization;
using System.Text.RegularExpressions;
using DiTakel.Contracts.V1.Common;
using DiTakel.Contracts.V1.Warehouse;

namespace DiTakel.Web.Areas.Warehouse.Models;

public sealed record QueueViewModel(WarehouseOrderPage Page, string? Q, string? Status);

public sealed record ShipmentsViewModel(WarehouseOrderPage Page, string? Q, string View);

/// <summary>What the user typed in the ship dialog, shown again with the error (server truth for everything else).</summary>
public sealed record ShipInput(string? TrackingNo, string? Courier, string? ShippedAt, string? FieldError);

/// <summary>What the user typed in the deliver dialog.</summary>
public sealed record DeliverInput(string? RecipientName, string? DeliveredAt, string? FieldError);

public sealed record OrderDetailViewModel(OrderDetail Order, string? Message, string? Error, ShipInput? Ship = null, DeliverInput? Deliver = null)
{
    public bool CanPack => Order.Status == "READY_FOR_FULFILLMENT";
    public bool CanShip => Order.Status == "PACKING";
    public bool CanDeliver => Order.Status == "SHIPPED";
}

public sealed record DashboardViewModel(Dashboard Dashboard, WarehouseOrderPage NextInQueue)
{
    public int Count(string status) => Dashboard.Counts.FirstOrDefault(c => c.Status == status)?.Count ?? 0;
}

public sealed record WarehouseErrorViewModel(int Status, string Title, string Message);

/// <summary>Only the field the Pack and Deliver commands accept. No status, actor or order fields can be posted.</summary>
public sealed class CommandForm
{
    public string? RowVersion { get; set; }
}

/// <summary>Only the fields the Ship command accepts.</summary>
/// <remarks>Ship and delivery times stay server-set (team decision pending on user-entered dates, C4/C5).</remarks>
public sealed class ShipForm
{
    public string? RowVersion { get; set; }
    public string? TrackingNo { get; set; }
    public string? Courier { get; set; }
    /// <summary>datetime-local value in WIB (yyyy-MM-ddTHH:mm).</summary>
    public string? ShippedAt { get; set; }
}

/// <summary>Only the fields the Deliver command accepts.</summary>
public sealed class DeliverForm
{
    public string? RowVersion { get; set; }
    public string? RecipientName { get; set; }
    /// <summary>datetime-local value in WIB (yyyy-MM-ddTHH:mm).</summary>
    public string? DeliveredAt { get; set; }
}

public static partial class WarehouseDisplay
{
    private static readonly TimeSpan Wib = TimeSpan.FromHours(7);
    private static readonly CultureInfo Indonesian = CultureInfo.GetCultureInfo("id-ID");

    // Labels and colours follow the team prototype (Prototipe DealerTrack.html).
    // NOTE: docs/04 lists different labels (Siap Gudang, Dikemas, Selesai); conflict C19 in WAREHOUSE-PLAN.md.
    public static string StatusLabel(string? status) => status switch
    {
        "SUBMITTED" => "Menunggu konfirmasi",
        "PROCESSING" => "Diproses",
        "READY_FOR_FULFILLMENT" => "Dikonfirmasi",
        "PACKING" => "Sedang dikemas",
        "SHIPPED" => "Dikirim",
        "DELIVERED" => "Diterima",
        "REJECTED" => "Ditolak",
        null => "Dibuat",
        _ => status
    };

    public static string StatusClass(string? status) => status switch
    {
        "SUBMITTED" => "status-dot-submitted",
        "READY_FOR_FULFILLMENT" => "status-dot-ready",
        "PACKING" => "status-dot-packing",
        "SHIPPED" => "status-dot-shipped",
        "DELIVERED" => "status-dot-delivered",
        "REJECTED" => "status-dot-rejected",
        _ => "status-dot-other"
    };

    public static string Time(DateTimeOffset value) => value.ToOffset(Wib).ToString("d MMM yyyy, HH.mm", Indonesian) + " WIB";

    /// <summary>Same rule as the API (spec 07: trim, upper ASCII, 8-20 letters/digits). The API re-validates; this only gives a quicker message.</summary>
    public static string NormalizeTracking(string? value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.All(char.IsAscii) ? trimmed.ToUpperInvariant() : trimmed;
    }

    public static bool IsValidTracking(string value) => TrackingPattern().IsMatch(value);

    [GeneratedRegex("^[A-Z0-9]{8,20}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex TrackingPattern();

    /// <summary>Team message catalogue (spec 07 MSG codes; texts as in the group's message list).</summary>
    public static string Msg(string code) => code switch
    {
        "MSG-42" => "Status order sudah berubah atau aksi tidak sah. Halaman dimuat ulang. (MSG-42)",
        "MSG-52" => "Nomor resi sudah digunakan order lain. (MSG-52)",
        "MSG-53" => "Nomor resi harus 8–20 huruf kapital atau angka dan kurir wajib dipilih. (MSG-53)",
        "MSG-61" => "Tanggal terima harus setelah tanggal kirim dan tidak di masa depan. (MSG-61)",
        _ => code
    };

    public static string? DoneMessage(string? done, OrderDetail order) => done switch
    {
        "packed" => $"Order {order.OrderNo} sedang dikemas. (MSG-50)",
        "shipped" => $"Order {order.OrderNo} dikirim dengan resi {order.Tracking?.Shipment?.TrackingNo}. (MSG-51)",
        "delivered" => $"Order {order.OrderNo} selesai (diterima). (MSG-60)",
        _ => null
    };

    /// <summary>Parses a datetime-local value typed in WIB.</summary>
    public static bool TryParseWib(string? value, out DateTimeOffset result)
    {
        result = default;
        if (!DateTime.TryParseExact(value, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)) return false;
        result = new DateTimeOffset(local, Wib);
        return true;
    }

    /// <summary>datetime-local value (WIB) for a form field.</summary>
    public static string ToWibInput(DateTimeOffset value) => value.ToOffset(Wib).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
}
