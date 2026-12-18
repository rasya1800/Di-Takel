using DiTakel.Domain.Modules.Identity;
using DiTakel.Domain.Modules.Catalog;
using DiTakel.Domain.Modules.Ordering.Entities;
using DiTakel.Domain.Modules.Logistics;
using DiTakel.Domain.Modules.Audit;
using Microsoft.EntityFrameworkCore;

namespace DiTakel.Infrastructure.Persistence;

public sealed class DiTakelDbContext(DbContextOptions<DiTakelDbContext> options) : DbContext(options)
{
    public DbSet<Dealer> Dealers => Set<Dealer>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AppRole> Roles => Set<AppRole>();
    public DbSet<AccessRight> Permissions => Set<AccessRight>();
    public DbSet<RolePermissionGrant> RolePermissions => Set<RolePermissionGrant>();
    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();
    public DbSet<RateLimitEvent> RateLimitEvents => Set<RateLimitEvent>();
    public DbSet<ApiSession> Sessions => Set<ApiSession>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<SalesOrder> Orders => Set<SalesOrder>();
    public DbSet<SalesOrderItem> OrderItems => Set<SalesOrderItem>();
    public DbSet<OrderHistory> OrderHistory => Set<OrderHistory>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Dealer>(e =>
        {
            e.ToTable("Dealers", "auth"); e.HasKey(x => x.DealerId).HasName("PK_auth_Dealers");
            e.Property(x => x.DealerId).ValueGeneratedOnAdd(); e.Property(x => x.Code).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Name).HasMaxLength(100); e.Property(x => x.Address).HasMaxLength(300);
            e.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_auth_Dealers_Code");
        });
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users", "auth"); e.HasKey(x => x.UserId).HasName("PK_auth_Users");
            e.Property(x => x.UserId).ValueGeneratedOnAdd(); e.Property(x => x.Phone).HasMaxLength(16).IsUnicode(false);
            e.Property(x => x.DisplayName).HasMaxLength(100); e.Property(x => x.RoleCode).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.CreatedUtc).HasColumnType("datetime2(3)"); e.Property(x => x.RowVersion).IsRowVersion(); e.HasIndex(x => x.Phone).IsUnique().HasDatabaseName("UX_auth_Users_Phone");
            e.HasIndex(x => x.DealerId).IsUnique().HasFilter("[DealerId] IS NOT NULL").HasDatabaseName("UX_auth_Users_DealerId");
            e.HasOne(x => x.Dealer).WithMany().HasForeignKey(x => x.DealerId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<AppRole>(e =>
        {
            e.ToTable("Roles", "auth"); e.HasKey(x => x.RoleCode).HasName("PK_auth_Roles");
            e.Property(x => x.RoleCode).HasMaxLength(20).IsUnicode(false); e.Property(x => x.DisplayName).HasMaxLength(60);
            e.Property(x => x.UpdatedUtc).HasColumnType("datetime2(3)"); e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<AccessRight>(e =>
        {
            e.ToTable("Permissions", "auth"); e.HasKey(x => x.PermissionCode).HasName("PK_auth_Permissions");
            e.Property(x => x.PermissionCode).HasMaxLength(80).IsUnicode(false); e.Property(x => x.DisplayName).HasMaxLength(100);
            e.Property(x => x.ModuleCode).HasMaxLength(30).IsUnicode(false);
        });
        modelBuilder.Entity<RolePermissionGrant>(e =>
        {
            e.ToTable("RolePermissions", "auth"); e.HasKey(x => new { x.RoleCode, x.PermissionCode }).HasName("PK_auth_RolePermissions");
            e.Property(x => x.RoleCode).HasMaxLength(20).IsUnicode(false); e.Property(x => x.PermissionCode).HasMaxLength(80).IsUnicode(false);
            e.Property(x => x.UpdatedUtc).HasColumnType("datetime2(3)"); e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne<AppRole>().WithMany().HasForeignKey(x => x.RoleCode).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<AccessRight>().WithMany().HasForeignKey(x => x.PermissionCode).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<OtpChallenge>(e =>
        {
            e.ToTable("OtpChallenges", "auth"); e.HasKey(x => x.ChallengeId).HasName("PK_auth_OtpChallenges");
            e.Property(x => x.Phone).HasMaxLength(16).IsUnicode(false); e.Property(x => x.BindingHash).HasColumnType("binary(32)");
            e.Property(x => x.CodeMac).HasColumnType("binary(32)"); e.Property(x => x.CreatedUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.ExpiresUtc).HasColumnType("datetime2(3)"); e.Property(x => x.ConsumedUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.RevokedUtc).HasColumnType("datetime2(3)"); e.HasIndex(x => new { x.Phone, x.CreatedUtc }).HasDatabaseName("IX_auth_OtpChallenges_Phone_CreatedUtc");
            e.HasIndex(x => x.ExpiresUtc).HasDatabaseName("IX_auth_OtpChallenges_ExpiresUtc");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<RateLimitEvent>(e =>
        {
            e.ToTable("RateLimitEvents", "auth"); e.HasKey(x => x.EventId).HasName("PK_auth_RateLimitEvents");
            e.Property(x => x.EventId).ValueGeneratedOnAdd(); e.Property(x => x.EventKind).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.ScopeKind).HasMaxLength(12).IsUnicode(false); e.Property(x => x.ScopeKey).HasColumnType("binary(32)");
            e.Property(x => x.OccurredUtc).HasColumnType("datetime2(3)");
            e.HasIndex(x => new { x.EventKind, x.ScopeKind, x.ScopeKey, x.OccurredUtc }).HasDatabaseName("IX_auth_RateLimitEvents_Scope");
        });
        modelBuilder.Entity<ApiSession>(e =>
        {
            e.ToTable("Sessions", "auth"); e.HasKey(x => x.SessionKeyHash).HasName("PK_auth_Sessions");
            e.Property(x => x.SessionKeyHash).HasColumnType("binary(32)");
            e.Property(x => x.CreatedUtc).HasColumnType("datetime2(3)"); e.Property(x => x.LastSeenUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.AbsoluteExpiresUtc).HasColumnType("datetime2(3)"); e.Property(x => x.RevokedUtc).HasColumnType("datetime2(3)");
            e.HasIndex(x => x.UserId).HasDatabaseName("IX_auth_Sessions_UserId"); e.HasIndex(x => x.AbsoluteExpiresUtc).HasDatabaseName("IX_auth_Sessions_AbsoluteExpiresUtc");
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<Product>(e =>
        {
            e.ToTable("Products", "catalog"); e.HasKey(x => x.ProductId).HasName("PK_catalog_Products");
            e.Property(x => x.ProductId).ValueGeneratedOnAdd(); e.Property(x => x.ProductCode).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.ProductName).HasMaxLength(120); e.Property(x => x.Unit).HasMaxLength(20); e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => x.ProductCode).IsUnique().HasDatabaseName("UX_catalog_Products_ProductCode");
            e.HasIndex(x => new { x.IsActive, x.ProductName }).HasDatabaseName("IX_catalog_Products_IsActive_ProductName");
        });
        modelBuilder.Entity<SalesOrder>(e =>
        {
            e.ToTable("Orders", "sales"); e.HasKey(x => x.OrderId).HasName("PK_sales_Orders");
            e.Property(x => x.OrderId).ValueGeneratedOnAdd(); e.Property(x => x.OrderNo).HasMaxLength(40).IsUnicode(false);
            e.Property(x => x.Status).HasConversion(v => ToDatabaseStatus(v), v => FromDatabaseStatus(v)).HasMaxLength(32).IsUnicode(false);
            e.Property(x => x.ShippingAddress).HasMaxLength(300); e.Property(x => x.CreatedUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.UpdatedUtc).HasColumnType("datetime2(3)"); e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => x.OrderNo).IsUnique().HasDatabaseName("UX_sales_Orders_OrderNo");
            e.HasIndex(x => new { x.DealerId, x.ClientRequestId }).IsUnique().HasDatabaseName("UX_sales_Orders_Dealer_ClientRequestId");
            e.HasIndex(x => new { x.DealerId, x.CreatedUtc }).HasDatabaseName("IX_sales_Orders_Dealer_CreatedUtc");
            e.HasIndex(x => new { x.Status, x.UpdatedUtc }).HasDatabaseName("IX_sales_Orders_Status_UpdatedUtc");
            e.HasOne<Dealer>().WithMany().HasForeignKey(x => x.DealerId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.NoAction);
            e.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<SalesOrderItem>(e =>
        {
            e.ToTable("OrderItems", "sales"); e.HasKey(x => x.OrderItemId).HasName("PK_sales_OrderItems");
            e.Property(x => x.OrderItemId).ValueGeneratedOnAdd(); e.Property(x => x.ProductCodeSnapshot).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.ProductNameSnapshot).HasMaxLength(120); e.Property(x => x.UnitSnapshot).HasMaxLength(20);
            e.HasIndex(x => new { x.OrderId, x.ProductId }).IsUnique().HasDatabaseName("UX_sales_OrderItems_Order_Product");
            e.HasIndex(x => x.ProductId).HasDatabaseName("IX_sales_OrderItems_ProductId");
            e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<OrderHistory>(e =>
        {
            e.ToTable("OrderHistory", "sales"); e.HasKey(x => x.HistoryId).HasName("PK_sales_OrderHistory");
            e.Property(x => x.HistoryId).ValueGeneratedOnAdd(); e.Property(x => x.FromStatus).HasConversion(v => v == null ? null : ToDatabaseStatus(v.Value), v => v == null ? null : FromDatabaseStatus(v)).HasMaxLength(32).IsUnicode(false);
            e.Property(x => x.ToStatus).HasConversion(v => ToDatabaseStatus(v), v => FromDatabaseStatus(v)).HasMaxLength(32).IsUnicode(false); e.Property(x => x.Note).HasMaxLength(300);
            e.Property(x => x.ChangedUtc).HasColumnType("datetime2(3)"); e.HasIndex(x => new { x.OrderId, x.HistoryId }).HasDatabaseName("IX_sales_OrderHistory_Order_History");
            e.HasOne<SalesOrder>().WithMany(x => x.History).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ChangedByUserId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<Shipment>(e =>
        {
            e.ToTable("Shipments", "logistics"); e.HasKey(x => x.ShipmentId).HasName("PK_logistics_Shipments");
            e.Property(x => x.ShipmentId).ValueGeneratedOnAdd(); e.Property(x => x.TrackingNo).HasMaxLength(24).IsUnicode(false);
            e.Property(x => x.ShippedUtc).HasColumnType("datetime2(3)"); e.Property(x => x.DeliveredUtc).HasColumnType("datetime2(3)");
            e.Property(x => x.Courier).HasMaxLength(40).IsUnicode(false); e.Property(x => x.RecipientName).HasMaxLength(100); // SQL 007 (T08)
            e.Property(x => x.ShipmentRecordedUtc).HasColumnType("datetime2(3)"); e.Property(x => x.DeliveryRecordedUtc).HasColumnType("datetime2(3)"); // SQL 008 (T08)
            e.HasIndex(x => x.OrderId).IsUnique().HasDatabaseName("UX_logistics_Shipments_OrderId");
            e.HasIndex(x => x.TrackingNo).IsUnique().HasDatabaseName("UX_logistics_Shipments_TrackingNo");
            e.HasOne<SalesOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ShippedByUserId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.DeliveredByUserId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<AuditEvent>(e =>
        {
            e.ToTable("Events", "audit"); e.HasKey(x => x.AuditId).HasName("PK_audit_Events"); e.Property(x => x.AuditId).ValueGeneratedOnAdd();
            e.Property(x => x.EventCode).HasMaxLength(40).IsUnicode(false); e.Property(x => x.ResourceType).HasMaxLength(40).IsUnicode(false);
            e.Property(x => x.ResourceId).HasMaxLength(64).IsUnicode(false); e.Property(x => x.Outcome).HasMaxLength(16).IsUnicode(false);
            e.Property(x => x.CorrelationId).HasMaxLength(64).IsUnicode(false); e.Property(x => x.CreatedUtc).HasColumnType("datetime2(3)"); e.Property(x => x.Detail).HasMaxLength(500);
            e.HasIndex(x => new { x.ResourceType, x.ResourceId, x.CreatedUtc }).HasDatabaseName("IX_audit_Events_Resource_CreatedUtc");
            e.HasIndex(x => x.CreatedUtc).HasDatabaseName("IX_audit_Events_CreatedUtc");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.NoAction);
        });
    }

    private static string ToDatabaseStatus(DiTakel.Domain.Modules.Ordering.OrderStatus status) => status switch
    {
        DiTakel.Domain.Modules.Ordering.OrderStatus.Submitted => "SUBMITTED",
        DiTakel.Domain.Modules.Ordering.OrderStatus.Processing => "PROCESSING",
        DiTakel.Domain.Modules.Ordering.OrderStatus.ReadyForFulfillment => "READY_FOR_FULFILLMENT",
        DiTakel.Domain.Modules.Ordering.OrderStatus.Packing => "PACKING",
        DiTakel.Domain.Modules.Ordering.OrderStatus.Shipped => "SHIPPED",
        DiTakel.Domain.Modules.Ordering.OrderStatus.Delivered => "DELIVERED",
        DiTakel.Domain.Modules.Ordering.OrderStatus.Rejected => "REJECTED",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    private static DiTakel.Domain.Modules.Ordering.OrderStatus FromDatabaseStatus(string status) => status switch
    {
        "SUBMITTED" => DiTakel.Domain.Modules.Ordering.OrderStatus.Submitted,
        "PROCESSING" => DiTakel.Domain.Modules.Ordering.OrderStatus.Processing,
        "READY_FOR_FULFILLMENT" => DiTakel.Domain.Modules.Ordering.OrderStatus.ReadyForFulfillment,
        "PACKING" => DiTakel.Domain.Modules.Ordering.OrderStatus.Packing,
        "SHIPPED" => DiTakel.Domain.Modules.Ordering.OrderStatus.Shipped,
        "DELIVERED" => DiTakel.Domain.Modules.Ordering.OrderStatus.Delivered,
        "REJECTED" => DiTakel.Domain.Modules.Ordering.OrderStatus.Rejected,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };
}
