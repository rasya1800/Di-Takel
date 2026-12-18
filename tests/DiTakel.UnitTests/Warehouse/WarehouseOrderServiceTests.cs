using DiTakel.Application.Modules.Fulfillment;
using DiTakel.Domain.Modules.Identity;
using DiTakel.Domain.Modules.Ordering;
using DiTakel.Domain.Modules.Ordering.Entities;
using DiTakel.Infrastructure.Modules.Fulfillment;
using DiTakel.Infrastructure.Modules.Tracking;
using DiTakel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace DiTakel.UnitTests.Warehouse;

/// <summary>
/// Use-case behaviour on the EF Core in-memory provider.
/// LIMITS: in-memory has no SQL transactions, no rowversion generation and no unique indexes, so it does NOT prove
/// SQL atomicity (ST-25), DB-level duplicate tracking (ST-24) or real concurrent updates (ST-21/UAT-10).
/// Those need the SQL Server integration tests, which are BLOCKED until a disposable DB is approved.
/// IDs: repo ST-16, ST-20, ST-21, ST-24, ST-28; group SR-09, SR-14, SR-15, SR-16, SR-27, TM-05, TM-08, TM-21; spec BR-15..19.
/// </summary>
public sealed class WarehouseOrderServiceTests : IDisposable
{
    private static readonly byte[] V1 = [0, 0, 0, 0, 0, 0, 0, 1];
    private const long Gudang = 5;
    private readonly DiTakelDbContext _db;
    private readonly WarehouseOrderService _service;
    private readonly WarehouseActor _actor = new(Gudang, "trace-1");

    public WarehouseOrderServiceTests()
    {
        var options = new DbContextOptionsBuilder<DiTakelDbContext>()
            .UseInMemoryDatabase("warehouse-" + Guid.NewGuid())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _db = new DiTakelDbContext(options);
        _db.Dealers.Add(new Dealer { DealerId = 1, Code = "DLR-A", Name = "Dealer Fiktif A", Address = "Jl. Contoh 1", IsActive = true });
        Seed(10, "DT-SUBMITTED", OrderStatus.Submitted, 1);
        Seed(11, "DT-PROCESSING", OrderStatus.Processing, 2);
        Seed(12, "DT-REJECTED", OrderStatus.Rejected, 3);
        Seed(20, "DT-READY", OrderStatus.ReadyForFulfillment, 4);
        Seed(21, "DT-PACKING", OrderStatus.Packing, 5);
        Seed(22, "DT-SHIPPED", OrderStatus.Shipped, 6);
        Seed(23, "DT-DELIVERED", OrderStatus.Delivered, 7);
        _db.Shipments.Add(new Domain.Modules.Logistics.Shipment { OrderId = 22, TrackingNo = "SIMTAKEN001", ShippedByUserId = Gudang, ShippedUtc = At(6) });
        _db.Shipments.Add(new Domain.Modules.Logistics.Shipment { OrderId = 23, TrackingNo = "SIMTAKEN002", ShippedByUserId = Gudang, ShippedUtc = At(7), DeliveredByUserId = Gudang, DeliveredUtc = At(8) });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
        _service = new WarehouseOrderService(_db, new TrackingProjection(_db), NullLogger<WarehouseOrderService>.Instance);
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task QueueListsOnlyReadyAndPackingOldestConfirmationFirst()
    {
        // DT-PACKING (21) was handed to the warehouse before DT-READY (20), so it comes first (spec 07 FR-11.1).
        _db.OrderHistory.Add(new OrderHistory { OrderId = 20, FromStatus = OrderStatus.Processing, ToStatus = OrderStatus.ReadyForFulfillment, ChangedByUserId = 3, ChangedUtc = At(30) });
        _db.OrderHistory.Add(new OrderHistory { OrderId = 21, FromStatus = OrderStatus.Processing, ToStatus = OrderStatus.ReadyForFulfillment, ChangedByUserId = 3, ChangedUtc = At(10) });
        await _db.SaveChangesAsync();
        var page = await _service.QueueAsync(null, 1, 20, null, default);
        Assert.Equal(["DT-PACKING", "DT-READY"], page.Items.Select(o => o.OrderNo));
        Assert.Equal(2, page.TotalCount);
        Assert.All(page.Items, o => Assert.False(string.IsNullOrEmpty(o.RowVersion)));
    }

    [Fact]
    public async Task ShipmentsListsShippedAndDeliveredWithAllowlistedFilter()
    {
        Assert.Equal(["DT-DELIVERED", "DT-SHIPPED"], (await _service.ShipmentsAsync(null, 1, 20, null, default)).Items.Select(o => o.OrderNo));
        Assert.Equal(["DT-SHIPPED"], (await _service.ShipmentsAsync(null, 1, 20, OrderStatus.Shipped, default)).Items.Select(o => o.OrderNo));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.ShipmentsAsync(null, 1, 20, OrderStatus.Submitted, default));
    }

    [Fact]
    public async Task SearchNeverReachesOrdersOutsideScope()
    {
        Assert.Empty((await _service.QueueAsync("SUBMITTED", 1, 20, null, default)).Items);
        Assert.Single((await _service.QueueAsync("READY", 1, 20, null, default)).Items);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(999)]
    public async Task DetailOutOfScopeOrMissingIsIndistinguishable(long id) => Assert.Null(await _service.DetailAsync(id, default));

    [Fact]
    public async Task DetailIncludesDealerItemsAndTracking()
    {
        var detail = await _service.DetailAsync(22, default);
        Assert.NotNull(detail);
        Assert.Equal("SHIPPED", detail.Status);
        Assert.Equal("Dealer Fiktif A", detail.DealerName);
        Assert.Single(detail.Items);
        Assert.Equal("SIMTAKEN001", detail.Tracking?.Shipment?.TrackingNo);
    }

    [Fact]
    public async Task PackMovesReadyToPackingAndWritesHistoryAndAudit()
    {
        var result = await _service.PackAsync(20, V1, _actor, default);

        Assert.Equal(WarehouseOutcome.Ok, result.Outcome);
        Assert.Equal("PACKING", result.Order?.Status);
        var history = await _db.OrderHistory.SingleAsync(h => h.OrderId == 20);
        Assert.Equal((OrderStatus.ReadyForFulfillment, OrderStatus.Packing, Gudang), (history.FromStatus!.Value, history.ToStatus, history.ChangedByUserId));
        var audit = await _db.AuditEvents.SingleAsync(a => a.ResourceId == "20");
        Assert.Equal(("ORDER_PACKED", "SUCCESS", "trace-1", (long?)Gudang), (audit.EventCode, audit.Outcome, audit.CorrelationId, audit.ActorUserId));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    public async Task CommandsOnOrdersBeforeHandoffAreNotFoundAndAuditedAsDenied(long id)
    {
        Assert.Equal(WarehouseOutcome.NotFound, (await _service.PackAsync(id, V1, _actor, default)).Outcome);
        Assert.Equal(WarehouseOutcome.NotFound, (await _service.ShipAsync(id, V1, "SIMNEW00001", "Kurir Simulasi A", null, _actor, default)).Outcome);
        Assert.Equal(WarehouseOutcome.NotFound, (await _service.DeliverAsync(id, V1, null, null, _actor, default)).Outcome);
        Assert.Empty(_db.OrderHistory);
        Assert.Equal(3, await _db.AuditEvents.CountAsync(a => a.Outcome == "DENIED" && a.ResourceId == id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(StatusOf(id), (await _db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == id)).Status);
    }

    [Fact]
    public async Task StaleRowVersionIsRejectedWithoutChange()
    {
        var result = await _service.PackAsync(20, [0, 0, 0, 0, 0, 0, 0, 9], _actor, default);
        Assert.Equal(WarehouseOutcome.StaleVersion, result.Outcome);
        Assert.Equal(OrderStatus.ReadyForFulfillment, (await _db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == 20)).Status);
        Assert.Empty(_db.OrderHistory);
    }

    [Fact]
    public async Task SecondStaffMemberWithTheOldVersionLoses()
    {
        Assert.Equal(WarehouseOutcome.Ok, (await _service.PackAsync(20, V1, _actor, default)).Outcome);
        // Gudang Dua still holds the page with the old state; the order is no longer READY.
        var second = await _service.PackAsync(20, V1, new WarehouseActor(6, "trace-2"), default);
        Assert.NotEqual(WarehouseOutcome.Ok, second.Outcome);
        Assert.Single(_db.OrderHistory.Where(h => h.OrderId == 20));
    }

    [Fact]
    public async Task SkippingAStepIsAnInvalidTransition()
    {
        Assert.Equal(WarehouseOutcome.InvalidTransition, (await _service.ShipAsync(20, V1, "SIMNEW00001", "Kurir Simulasi A", null, _actor, default)).Outcome);
        Assert.Equal(WarehouseOutcome.InvalidTransition, (await _service.DeliverAsync(21, V1, null, null, _actor, default)).Outcome);
        Assert.Empty(_db.OrderHistory);
    }

    [Fact]
    public async Task ShipRequiresAnAllowedCourier()
    {
        Assert.Equal(WarehouseOutcome.InvalidCourier, (await _service.ShipAsync(21, V1, "SIMNEW00001", null, null, _actor, default)).Outcome);
        Assert.Equal(WarehouseOutcome.InvalidCourier, (await _service.ShipAsync(21, V1, "SIMNEW00001", "Kurir Asli JNE", null, _actor, default)).Outcome);
        Assert.Equal(2, await _db.Shipments.CountAsync());
    }

    [Fact]
    public async Task ShipStoresCourierAndDeliverStoresRecipient()
    {
        var shipped = await _service.ShipAsync(21, V1, "SIMCUR00001", "Kurir Simulasi B", null, _actor, default);
        Assert.Equal("Kurir Simulasi B", shipped.Order?.Tracking?.Shipment?.Courier);
        var delivered = await _service.DeliverAsync(21, Convert.FromBase64String(shipped.Order!.RowVersion), "  Budi Penerima  ", null, _actor, default);
        Assert.Equal("Budi Penerima", delivered.Order?.Tracking?.Shipment?.RecipientName);
    }

    [Fact]
    public async Task DeliverRejectsTooLongRecipient()
    {
        Assert.Equal(WarehouseOutcome.InvalidRecipient, (await _service.DeliverAsync(22, V1, new string('x', 101), null, _actor, default)).Outcome);
        Assert.Equal(OrderStatus.Shipped, (await _db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == 22)).Status);
    }

    [Fact]
    public async Task ShipmentSearchFindsByTrackingNumber()
    {
        var page = await _service.ShipmentsAsync("TAKEN002", 1, 20, null, default);
        Assert.Equal(["DT-DELIVERED"], page.Items.Select(o => o.OrderNo));
    }

    [Fact]
    public async Task ShipRejectsAFutureShipTime()
    {
        var result = await _service.ShipAsync(21, V1, "SIMFUTURE01", "Kurir Simulasi A", DateTimeOffset.UtcNow.AddDays(1), _actor, default);
        Assert.Equal(WarehouseOutcome.InvalidShipTime, result.Outcome);
        Assert.Equal(OrderStatus.Packing, (await _db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == 21)).Status);
    }

    [Fact]
    public async Task ShipStoresTypedTimeAndSystemRecordedTime()
    {
        var typed = new DateTimeOffset(2026, 12, 18, 2, 0, 0, TimeSpan.Zero);
        var result = await _service.ShipAsync(21, V1, "SIMTYPED001", "Kurir Simulasi A", typed, _actor, default);
        Assert.Equal(WarehouseOutcome.Ok, result.Outcome);
        var shipment = await _db.Shipments.AsNoTracking().SingleAsync(s => s.OrderId == 21);
        Assert.Equal(typed.UtcDateTime, shipment.ShippedUtc);
        Assert.NotNull(shipment.ShipmentRecordedUtc);
        Assert.Equal(Gudang, shipment.ShippedByUserId);
    }

    [Fact]
    public async Task DeliverRejectsReceivedTimeBeforeShipTime()
    {
        var result = await _service.DeliverAsync(22, V1, null, new DateTimeOffset(At(5)), _actor, default); // shipped At(6)
        Assert.Equal(WarehouseOutcome.InvalidReceivedTime, result.Outcome);
        Assert.Equal(OrderStatus.Shipped, (await _db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == 22)).Status);
    }

    [Fact]
    public async Task QueueRowsCarryDealerConfirmTimeAndItemCount()
    {
        _db.OrderHistory.Add(new OrderHistory { OrderId = 20, FromStatus = OrderStatus.Processing, ToStatus = OrderStatus.ReadyForFulfillment, ChangedByUserId = 3, ChangedUtc = At(30) });
        await _db.SaveChangesAsync();
        var row = (await _service.QueueAsync(null, 1, 20, OrderStatus.ReadyForFulfillment, default)).Items.Single();
        Assert.Equal(("DT-READY", "Dealer Fiktif A", 1), (row.OrderNo, row.DealerName, row.ItemCount));
        Assert.Equal(new DateTimeOffset(At(30)), row.ConfirmedUtc);
    }

    [Fact]
    public async Task DashboardCountsDeliveredTodayInWib()
    {
        // Order 23 was received 18 Dec 01:08 UTC = 08:08 WIB. "Today" = 18 Dec WIB.
        var at = new FixedTime(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
        var service = new WarehouseOrderService(_db, new TrackingProjection(_db), NullLogger<WarehouseOrderService>.Instance, at);
        Assert.Equal(1, (await service.DashboardAsync(default)).DeliveredToday);
        var nextDay = new WarehouseOrderService(_db, new TrackingProjection(_db), NullLogger<WarehouseOrderService>.Instance,
            new FixedTime(new DateTimeOffset(2026, 12, 18, 18, 0, 0, TimeSpan.Zero))); // 19 Dec 01:00 WIB
        Assert.Equal(0, (await nextDay.DashboardAsync(default)).DeliveredToday);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task DeliveredIsFinal()
    {
        Assert.Equal(WarehouseOutcome.InvalidTransition, (await _service.DeliverAsync(23, V1, null, null, _actor, default)).Outcome);
        Assert.Equal(WarehouseOutcome.InvalidTransition, (await _service.PackAsync(23, V1, _actor, default)).Outcome);
        Assert.Equal(WarehouseOutcome.InvalidTransition, (await _service.ShipAsync(23, V1, "SIMNEW00001", "Kurir Simulasi A", null, _actor, default)).Outcome);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("SIM-12")]
    [InlineData("")]
    public async Task ShipRejectsBadTrackingWithoutPartialRecords(string tracking)
    {
        Assert.Equal(WarehouseOutcome.InvalidTracking, (await _service.ShipAsync(21, V1, tracking, "Kurir Simulasi A", null, _actor, default)).Outcome);
        Assert.Equal(2, await _db.Shipments.CountAsync());
        Assert.Equal(OrderStatus.Packing, (await _db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == 21)).Status);
    }

    [Fact]
    public async Task ShipRejectsATrackingNumberAlreadyUsed()
    {
        Assert.Equal(WarehouseOutcome.DuplicateTracking, (await _service.ShipAsync(21, V1, "simtaken001", "Kurir Simulasi A", null, _actor, default)).Outcome);
        Assert.Equal(OrderStatus.Packing, (await _db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == 21)).Status);
    }

    [Fact]
    public async Task ShipStoresNormalizedTrackingWithHistoryAndAudit()
    {
        var result = await _service.ShipAsync(21, V1, " simdemo0001 ", "Kurir Simulasi A", null, _actor, default);

        Assert.Equal(WarehouseOutcome.Ok, result.Outcome);
        Assert.Equal("SHIPPED", result.Order?.Status);
        Assert.Equal("SIMDEMO0001", result.Order?.Tracking?.Shipment?.TrackingNo);
        var shipment = await _db.Shipments.SingleAsync(s => s.OrderId == 21);
        Assert.Equal(Gudang, shipment.ShippedByUserId);
        Assert.Contains(_db.OrderHistory, h => h.OrderId == 21 && h.ToStatus == OrderStatus.Shipped);
        Assert.Contains(_db.AuditEvents, a => a.ResourceId == "21" && a.EventCode == "ORDER_SHIPPED" && a.Detail == "trackingNo=SIMDEMO0001;courier=Kurir Simulasi A");
    }

    [Fact]
    public async Task DeliverSetsDeliveryFactsAndStatus()
    {
        var result = await _service.DeliverAsync(22, V1, null, null, _actor, default);

        Assert.Equal(WarehouseOutcome.Ok, result.Outcome);
        Assert.Equal("DELIVERED", result.Order?.Status);
        var shipment = await _db.Shipments.AsNoTracking().SingleAsync(s => s.OrderId == 22);
        Assert.Equal(Gudang, shipment.DeliveredByUserId);
        Assert.True(shipment.DeliveredUtc >= shipment.ShippedUtc);
        Assert.Contains(_db.AuditEvents, a => a.ResourceId == "22" && a.EventCode == "ORDER_DELIVERED");
    }

    [Fact]
    public async Task FullWarehouseFlowReadyToDelivered()
    {
        var packed = await _service.PackAsync(20, V1, _actor, default);
        var shipped = await _service.ShipAsync(20, Decode(packed.Order!.RowVersion), "SIMFLOW0001", "Kurir Simulasi A", null, _actor, default);
        var delivered = await _service.DeliverAsync(20, Decode(shipped.Order!.RowVersion), null, null, _actor, default);

        Assert.Equal("DELIVERED", delivered.Order?.Status);
        Assert.Equal(["PACKING", "SHIPPED", "DELIVERED"], delivered.Order!.Tracking!.History.Select(h => h.ToStatus));
    }

    [Fact]
    public async Task DashboardCountsOnlyWarehouseStatuses()
    {
        var dashboard = await _service.DashboardAsync(default);
        Assert.Equal("WAREHOUSE", dashboard.Role);
        Assert.Equal(["READY_FOR_FULFILLMENT", "PACKING", "SHIPPED", "DELIVERED"], dashboard.Counts.Select(c => c.Status));
        Assert.All(dashboard.Counts, c => Assert.Equal(1, c.Count));
        Assert.DoesNotContain(dashboard.RecentOrders, o => o.Status is "SUBMITTED" or "PROCESSING" or "REJECTED");
    }

    private void Seed(long id, string no, OrderStatus status, int minute)
    {
        _db.Orders.Add(new SalesOrder
        {
            OrderId = id, OrderNo = no, DealerId = 1, CreatedByUserId = 1, ClientRequestId = Guid.NewGuid(), Status = status,
            ShippingAddress = "Jl. Contoh 1", TotalQty = 3, CreatedUtc = At(minute), UpdatedUtc = At(minute), RowVersion = V1
        });
        _db.OrderItems.Add(new SalesOrderItem { OrderId = id, ProductId = 1, ProductCodeSnapshot = "P-1", ProductNameSnapshot = "Produk Fiktif", UnitSnapshot = "pcs", Qty = 3 });
    }

    private static OrderStatus StatusOf(long id) => id switch { 10 => OrderStatus.Submitted, 11 => OrderStatus.Processing, _ => OrderStatus.Rejected };
    private static DateTime At(int minute) => new(2026, 12, 18, 1, minute, 0, DateTimeKind.Utc);
    private static byte[] Decode(string value) => Convert.FromBase64String(value);
}
