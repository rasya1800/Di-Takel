using DiTakel.Domain.Modules.Identity;
using DiTakel.Domain.Modules.Ordering;

namespace DiTakel.Domain.Modules.Catalog
{
    public sealed class Product
    {
        public long ProductId { get; set; }
        public string ProductCode { get; set; } = "";
        public string ProductName { get; set; } = "";
        public string Unit { get; set; } = "";
        public string? Description { get; set; }
        public bool IsActive { get; set; }
    }
}

namespace DiTakel.Domain.Modules.Ordering.Entities
{
    public sealed class SalesOrder
    {
        public long OrderId { get; set; }
        public string OrderNo { get; set; } = "";
        public long DealerId { get; set; }
        public long CreatedByUserId { get; set; }
        public Guid ClientRequestId { get; set; }
        public OrderStatus Status { get; set; }
        public string ShippingAddress { get; set; } = "";
        public int TotalQty { get; set; }
        public DateTime CreatedUtc { get; set; }
        public DateTime UpdatedUtc { get; set; }
        public byte[] RowVersion { get; set; } = [];
        public List<SalesOrderItem> Items { get; set; } = [];
        public List<OrderHistory> History { get; set; } = [];
    }

    public sealed class SalesOrderItem
    {
        public long OrderItemId { get; set; }
        public long OrderId { get; set; }
        public long ProductId { get; set; }
        public string ProductCodeSnapshot { get; set; } = "";
        public string ProductNameSnapshot { get; set; } = "";
        public string UnitSnapshot { get; set; } = "";
        public int Qty { get; set; }
    }

    public sealed class OrderHistory
    {
        public long HistoryId { get; set; }
        public long OrderId { get; set; }
        public OrderStatus? FromStatus { get; set; }
        public OrderStatus ToStatus { get; set; }
        public long ChangedByUserId { get; set; }
        public string? Note { get; set; }
        public DateTime ChangedUtc { get; set; }
    }
}

namespace DiTakel.Domain.Modules.Logistics
{
    public sealed class Shipment
    {
        public long ShipmentId { get; set; }
        public long OrderId { get; set; }
        public string TrackingNo { get; set; } = "";
        public long ShippedByUserId { get; set; }
        public DateTime ShippedUtc { get; set; }
        public long? DeliveredByUserId { get; set; }
        public DateTime? DeliveredUtc { get; set; }
        /// <summary>T08 / spec 07 BR-16: simulated courier, one of WarehouseCouriers. Column added by SQL 007 (DBA review).</summary>
        public string? Courier { get; set; }
        /// <summary>T08 / spec 07 FR-13.2: optional fictional recipient name, max 100. Column added by SQL 007 (DBA review).</summary>
        public string? RecipientName { get; set; }
        /// <summary>System time the ship step was saved (SQL 008). ShippedUtc holds the typed ship time.</summary>
        public DateTime? ShipmentRecordedUtc { get; set; }
        /// <summary>System time the delivery step was saved (SQL 008). DeliveredUtc holds the typed received time.</summary>
        public DateTime? DeliveryRecordedUtc { get; set; }
    }
}

namespace DiTakel.Domain.Modules.Audit
{
    public sealed class AuditEvent
    {
        public long AuditId { get; set; }
        public long? ActorUserId { get; set; }
        public string EventCode { get; set; } = "";
        public string ResourceType { get; set; } = "";
        public string? ResourceId { get; set; }
        public string Outcome { get; set; } = "";
        public string CorrelationId { get; set; } = "";
        public DateTime CreatedUtc { get; set; }
        public string? Detail { get; set; }
    }
}
