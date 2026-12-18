/* Admin + configurable role permissions. DBA review/execute only after 001-008. */
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
IF DB_NAME() <> N'DiTakel_Training' THROW 51000, 'Wrong database. Select DiTakel_Training explicitly.', 1;
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL OR (SELECT COUNT(*) FROM dbo.SchemaVersions WHERE VersionNo IN (1,2,3,5,6,7,8)) <> 7
    THROW 51002, 'Run versions 001 through 008 first.', 1;
DECLARE @Version int = 9;
DECLARE @ScriptHash binary(32) = 0xc9c5effd1b8c8e4ec81f71b3d1bff82b24140149b8ec54780ae6422a66faa8c3;
IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = @Version)
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = @Version AND ScriptHash = @ScriptHash) RETURN;
    THROW 51001, 'Schema version 009 hash mismatch. DBA review required.', 1;
END;

BEGIN TRY
    BEGIN TRANSACTION;
    ALTER TABLE auth.Users DROP CONSTRAINT CK_auth_Users_RoleDealer;
    ALTER TABLE auth.Users ADD CONSTRAINT CK_auth_Users_RoleDealer CHECK
      (RoleCode IN ('DEALER','SALES_ADMIN','WAREHOUSE','ADMIN') AND ((RoleCode = 'DEALER' AND DealerId IS NOT NULL) OR (RoleCode <> 'DEALER' AND DealerId IS NULL)));

    ALTER TABLE auth.Users ADD RowVersion rowversion NOT NULL;
    CREATE TABLE auth.Roles
    (
        RoleCode varchar(20) NOT NULL CONSTRAINT PK_auth_Roles PRIMARY KEY,
        DisplayName nvarchar(60) NOT NULL,
        IsSystem bit NOT NULL CONSTRAINT DF_auth_Roles_IsSystem DEFAULT 1,
        UpdatedByUserId bigint NULL,
        UpdatedUtc datetime2(3) NOT NULL CONSTRAINT DF_auth_Roles_UpdatedUtc DEFAULT SYSUTCDATETIME(),
        RowVersion rowversion NOT NULL
    );
    CREATE TABLE auth.Permissions
    (
        PermissionCode varchar(80) NOT NULL CONSTRAINT PK_auth_Permissions PRIMARY KEY,
        DisplayName nvarchar(100) NOT NULL,
        ModuleCode varchar(30) NOT NULL
    );
    CREATE TABLE auth.RolePermissions
    (
        RoleCode varchar(20) NOT NULL,
        PermissionCode varchar(80) NOT NULL,
        IsAllowed bit NOT NULL,
        UpdatedByUserId bigint NOT NULL,
        UpdatedUtc datetime2(3) NOT NULL,
        RowVersion rowversion NOT NULL,
        CONSTRAINT PK_auth_RolePermissions PRIMARY KEY(RoleCode, PermissionCode),
        CONSTRAINT FK_auth_RolePermissions_Roles FOREIGN KEY(RoleCode) REFERENCES auth.Roles(RoleCode),
        CONSTRAINT FK_auth_RolePermissions_Permissions FOREIGN KEY(PermissionCode) REFERENCES auth.Permissions(PermissionCode),
        CONSTRAINT FK_auth_RolePermissions_Users FOREIGN KEY(UpdatedByUserId) REFERENCES auth.Users(UserId)
    );
    INSERT auth.Roles(RoleCode,DisplayName,IsSystem,UpdatedUtc) VALUES
      ('DEALER',N'Dealer',1,SYSUTCDATETIME()),('SALES_ADMIN',N'Admin Penjualan',1,SYSUTCDATETIME()),('WAREHOUSE',N'Petugas Gudang',1,SYSUTCDATETIME()),('ADMIN',N'Admin Sistem',1,SYSUTCDATETIME());
    IF EXISTS (SELECT 1 FROM auth.Users WHERE Phone = '+12025550107' AND (DisplayName <> N'Admin Demo' OR RoleCode <> 'ADMIN' OR DealerId IS NOT NULL OR IsActive <> 1))
        THROW 51003, 'Existing admin demo account differs from expected seed; DBA review required.', 1;
    IF NOT EXISTS (SELECT 1 FROM auth.Users WHERE Phone = '+12025550107')
        INSERT auth.Users(Phone,DisplayName,RoleCode,DealerId,IsActive,CreatedUtc)
        VALUES('+12025550107',N'Admin Demo','ADMIN',NULL,1,SYSUTCDATETIME());
    ALTER TABLE auth.Users ADD CONSTRAINT FK_auth_Users_Roles FOREIGN KEY(RoleCode) REFERENCES auth.Roles(RoleCode);
    ALTER TABLE auth.Roles ADD CONSTRAINT FK_auth_Roles_Users FOREIGN KEY(UpdatedByUserId) REFERENCES auth.Users(UserId);
    INSERT auth.Permissions(PermissionCode,DisplayName,ModuleCode) VALUES
      ('dashboard.view',N'Lihat dashboard','dashboard'),
      ('dealer.catalog.view',N'Lihat katalog','dealer'),('dealer.orders.create',N'Buat pesanan','dealer'),('dealer.orders.view',N'Lihat pesanan sendiri','dealer'),
      ('sales.orders.view',N'Lihat pesanan penjualan','sales'),('sales.orders.process',N'Memproses pesanan','sales'),('sales.orders.handoff',N'Serahkan pesanan ke gudang','sales'),('sales.orders.reject',N'Menolak pesanan','sales'),
      ('warehouse.queue.view',N'Lihat antrean gudang','warehouse'),('warehouse.shipments.view',N'Lihat status pengiriman','warehouse'),('warehouse.orders.pack',N'Mengemas pesanan','warehouse'),('warehouse.orders.ship',N'Mencatat pengiriman','warehouse'),('warehouse.orders.deliver',N'Mencatat penerimaan','warehouse'),
      ('admin.users.view',N'Lihat pengguna','admin'),('admin.users.manage',N'Kelola pengguna','admin'),('admin.rbac.view',N'Lihat matriks akses','admin'),('admin.rbac.manage',N'Mengelola matriks akses','admin');

    DECLARE @AdminUserId bigint = (SELECT UserId FROM auth.Users WHERE Phone = '+12025550107');
    INSERT auth.RolePermissions(RoleCode,PermissionCode,IsAllowed,UpdatedByUserId,UpdatedUtc)
    SELECT defaults.RoleCode,defaults.PermissionCode,1,@AdminUserId,SYSUTCDATETIME()
    FROM (VALUES
      ('DEALER','dashboard.view'),('DEALER','dealer.catalog.view'),('DEALER','dealer.orders.create'),('DEALER','dealer.orders.view'),
      ('SALES_ADMIN','dashboard.view'),('SALES_ADMIN','sales.orders.view'),('SALES_ADMIN','sales.orders.process'),('SALES_ADMIN','sales.orders.handoff'),('SALES_ADMIN','sales.orders.reject'),
      ('WAREHOUSE','dashboard.view'),('WAREHOUSE','warehouse.queue.view'),('WAREHOUSE','warehouse.shipments.view'),('WAREHOUSE','warehouse.orders.pack'),('WAREHOUSE','warehouse.orders.ship'),('WAREHOUSE','warehouse.orders.deliver'),
      ('ADMIN','dashboard.view'),('ADMIN','admin.users.view'),('ADMIN','admin.users.manage'),('ADMIN','admin.rbac.view'),('ADMIN','admin.rbac.manage')
    ) defaults(RoleCode,PermissionCode);
    INSERT dbo.SchemaVersions(VersionNo,ScriptHash) VALUES(@Version,@ScriptHash);
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
