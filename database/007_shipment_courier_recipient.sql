/* Version 007 | T08 warehouse | DRAFT for DBA review, NOT executed by the app.
   Why: spec 07 BR-16 / FR-12.2 (courier required when shipping) and FR-13.2 (optional recipient name on delivery).
   Change: two nullable columns on logistics.Shipments, an allowlist CHECK on Courier, and a column UPDATE grant
   for RecipientName (set at delivery). Ship and delivery times stay server-set (ShippedUtc / DeliveredUtc).
   Nullable so existing shipment rows stay valid; the API requires Courier on every new shipment.
   Rollback (DBA only): REVOKE UPDATE (RecipientName) ...; ALTER TABLE logistics.Shipments DROP CONSTRAINT CK_logistics_Shipments_Courier;
   DROP COLUMN Courier, RecipientName; DELETE dbo.SchemaVersions WHERE VersionNo = 7. */
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
IF DB_NAME() <> N'DiTakel_Training' THROW 51000, 'Wrong database. Select DiTakel_Training explicitly.', 1;
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = 6) THROW 51002, 'Run version 006 first.', 1;
DECLARE @Version int = 7;
DECLARE @ScriptHash binary(32) = 0xdf61bc5bef1de883aca8ba6f2c47c5472dda469fc297cf994d49a757ef4d981a;
IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = @Version)
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = @Version AND ScriptHash = @ScriptHash) RETURN;
    THROW 51001, 'Schema version 007 hash mismatch. DBA review required.', 1;
END;

BEGIN TRY
    BEGIN TRANSACTION;
    ALTER TABLE logistics.Shipments ADD Courier varchar(40) NULL, RecipientName nvarchar(100) NULL;
    EXEC(N'ALTER TABLE logistics.Shipments ADD CONSTRAINT CK_logistics_Shipments_Courier CHECK
        (Courier IS NULL OR Courier IN (''Kurir Simulasi A'', ''Kurir Simulasi B'', ''Kurir Simulasi C''))');
    GRANT UPDATE (RecipientName) ON logistics.Shipments TO ditakel_runtime_role;
    INSERT dbo.SchemaVersions(VersionNo,ScriptHash) VALUES(@Version,@ScriptHash);
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
