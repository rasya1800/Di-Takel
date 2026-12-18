using DiTakel.Application.Modules.Fulfillment;
using DiTakel.Domain.Modules.Ordering;
using DiTakel.Web.Areas.Warehouse.Models;

namespace DiTakel.UnitTests.Warehouse;

/// <summary>Pure rules. Test IDs: repo ST-16/ST-20/ST-21; group SR-10, SR-14, TM-05, TM-21; spec BR-15/BR-16.</summary>
public sealed class WarehouseRulesTests
{
    [Theory]
    [InlineData("SIM2026000123", "SIM2026000123")]          // spec 07 FT-F-04 data
    [InlineData("  sim2026000123 ", "SIM2026000123")]
    [InlineData("ABCD1234", "ABCD1234")]                    // 8 = minimum
    [InlineData("ABCDEFGHIJ0123456789", "ABCDEFGHIJ0123456789")] // 20 = maximum
    public void TrackingValidAfterTrimAndUpper(string input, string expected)
    {
        var normalized = TrackingNumber.Normalize(input);
        Assert.Equal(expected, normalized);
        Assert.True(TrackingNumber.IsValid(normalized));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]                     // spec 07 FT-F-06 data
    [InlineData("SIM-12")]                  // spec 07 FT-F-06 data
    [InlineData("ABC1234")]                 // 7 chars
    [InlineData("ABCDEFGHIJ0123456789X")]   // 21 chars
    [InlineData("SIM-2026000123")]          // dash not allowed
    [InlineData("SIM 2026000123")]
    [InlineData("SIM2026_00123")]
    [InlineData("SIMı2026000123")]          // non-ASCII must not fold into a valid number
    [InlineData("SIM2026000123<script>")]
    public void TrackingInvalid(string input) => Assert.False(TrackingNumber.IsValid(TrackingNumber.Normalize(input)));

    [Theory]
    [InlineData(-5, true)]
    [InlineData(0, true)]
    [InlineData(1, true)]      // 1 minute tolerance
    [InlineData(2, false)]     // future (FT-F-07 "besok" is far beyond this)
    [InlineData(1440, false)]
    public void ShipTimeMustNotBeInTheFuture(int minutesFromNow, bool ok)
    {
        var now = new DateTime(2026, 12, 18, 3, 0, 0, DateTimeKind.Utc);
        Assert.Equal(ok, ShipmentTimeRule.IsValidShipTime(now.AddMinutes(minutesFromNow), now, now.AddDays(-1)));
    }

    [Fact]
    public void ShipTimeMustNotBeBeforeTheOrderExisted()
    {
        var now = new DateTime(2026, 12, 18, 3, 0, 0, DateTimeKind.Utc);
        Assert.False(ShipmentTimeRule.IsValidShipTime(now.AddDays(-2), now, now.AddDays(-1)));
    }

    [Theory]
    [InlineData(-60, false)]   // before ship time (FT-F-09)
    [InlineData(0, true)]      // same as ship time
    [InlineData(30, true)]
    [InlineData(200, false)]   // after now (future)
    public void ReceivedTimeBetweenShipTimeAndNow(int minutesAfterShip, bool ok)
    {
        var shipped = new DateTime(2026, 12, 18, 1, 0, 0, DateTimeKind.Utc);
        var now = shipped.AddMinutes(120);
        Assert.Equal(ok, ShipmentTimeRule.IsValidReceivedTime(shipped.AddMinutes(minutesAfterShip), shipped, now));
    }

    [Fact]
    public void WibDayIsMidnightToMidnightInUtcPlus7()
    {
        var (from, to) = WibDay.Of(new DateTime(2026, 12, 18, 20, 0, 0, DateTimeKind.Utc)); // 19 Dec 03:00 WIB
        Assert.Equal(new DateTime(2026, 12, 18, 17, 0, 0, DateTimeKind.Utc), from);
        Assert.Equal(new DateTime(2026, 12, 19, 17, 0, 0, DateTimeKind.Utc), to);
    }

    [Theory]
    [InlineData("AAAAAAAAAAE=", true)]
    [InlineData("AAAAAAAAAAA", false)]
    [InlineData("AAAAAAAAAAAAAAA=", false)]
    [InlineData("not-base64!!", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void RowVersionMustBeBase64Of8Bytes(string? value, bool ok) => Assert.Equal(ok, RowVersionCodec.TryDecode(value, out _));

    public static TheoryData<OrderStatus, WarehouseCommand, bool> TransitionMatrix()
    {
        var data = new TheoryData<OrderStatus, WarehouseCommand, bool>();
        foreach (var status in Enum.GetValues<OrderStatus>())
        foreach (var command in Enum.GetValues<WarehouseCommand>())
        {
            var allowed = (status, command) is (OrderStatus.ReadyForFulfillment, WarehouseCommand.Pack)
                or (OrderStatus.Packing, WarehouseCommand.Ship)
                or (OrderStatus.Shipped, WarehouseCommand.Deliver);
            data.Add(status, command, allowed);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(TransitionMatrix))]
    public void OnlyTheNextStepIsAllowedNoSkipNoBackNoActionAfterDelivered(OrderStatus status, WarehouseCommand command, bool expected) =>
        Assert.Equal(expected, WarehouseTransitions.IsAllowed(status, command));

    [Theory]
    [InlineData(OrderStatus.Submitted, false)]
    [InlineData(OrderStatus.Processing, false)]
    [InlineData(OrderStatus.Rejected, false)]
    [InlineData(OrderStatus.ReadyForFulfillment, true)]
    [InlineData(OrderStatus.Packing, true)]
    [InlineData(OrderStatus.Shipped, true)]
    [InlineData(OrderStatus.Delivered, true)]
    public void WarehouseSeesOnlyOrdersAfterHandoff(OrderStatus status, bool visible) => Assert.Equal(visible, WarehouseScope.IsVisible(status));

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("SHIPPED", true)]
    [InlineData("DELIVERED", true)]
    [InlineData("PACKING", false)]
    [InlineData("shipped", false)]
    [InlineData("SUBMITTED", false)]
    public void ShipmentFilterIsAnAllowlist(string? value, bool ok) => Assert.Equal(ok, WireStatus.TryParseShipmentFilter(value, out _));

    [Theory]
    [InlineData(" sim2026000123 ", true)]
    [InlineData("SIM-12", false)]
    [InlineData("SIMı2026000123", false)]
    public void WebTrackingCheckMatchesApiRule(string input, bool ok)
    {
        Assert.Equal(ok, WarehouseDisplay.IsValidTracking(WarehouseDisplay.NormalizeTracking(input)));
        Assert.Equal(ok, TrackingNumber.IsValid(TrackingNumber.Normalize(input)));
    }

    [Fact]
    public void WebTimeIsShownInWIB()
    {
        var text = WarehouseDisplay.Time(new DateTimeOffset(2026, 12, 18, 17, 30, 0, TimeSpan.Zero));
        Assert.Contains("19", text, StringComparison.Ordinal);       // next day in WIB
        Assert.Contains("00.30", text, StringComparison.Ordinal);       // id-ID time like the prototype
        Assert.EndsWith("WIB", text, StringComparison.Ordinal);
    }
}

/// <summary>Spec 07 MSG codes shown by the Web pages (texts from the group's message list).</summary>
public sealed class WarehouseMessageTests
{
    private static readonly DiTakel.Contracts.V1.Common.OrderDetail Order = new(1, "DT-1", "SHIPPED", 1, default, default, "AAAAAAAAAAE=", "D", "Dealer", "Alamat", [],
        new DiTakel.Contracts.V1.Common.Tracking(1, "DT-1", "SHIPPED", new DiTakel.Contracts.V1.Common.Shipment("SIM2026000123", default, null, "Kurir Simulasi A"), []));

    [Theory]
    [InlineData("packed", "Order DT-1 sedang dikemas. (MSG-50)")]
    [InlineData("shipped", "Order DT-1 dikirim dengan resi SIM2026000123. (MSG-51)")]
    [InlineData("delivered", "Order DT-1 selesai (diterima). (MSG-60)")]
    public void SuccessMessages(string done, string expected) => Assert.Equal(expected, WarehouseDisplay.DoneMessage(done, Order));

    [Theory]
    [InlineData("MSG-42", "Status order sudah berubah")]
    [InlineData("MSG-52", "sudah digunakan order lain")]
    [InlineData("MSG-53", "8–20 huruf kapital atau angka dan kurir wajib dipilih")]
    [InlineData("MSG-61", "setelah tanggal kirim dan tidak di masa depan")]
    public void ErrorMessages(string code, string fragment)
    {
        Assert.Contains(fragment, WarehouseDisplay.Msg(code), StringComparison.Ordinal);
        Assert.EndsWith("(" + code + ")", WarehouseDisplay.Msg(code), StringComparison.Ordinal);
    }

    [Fact]
    public void TypedWibTimeIsConvertedToUtc()
    {
        Assert.True(WarehouseDisplay.TryParseWib("2026-12-18T10:30", out var at));
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 3, 30, 0, TimeSpan.Zero), at.ToUniversalTime());
        Assert.False(WarehouseDisplay.TryParseWib("besok", out _));
    }
}
