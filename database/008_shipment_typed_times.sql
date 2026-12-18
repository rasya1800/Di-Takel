/* Version 008 | T08 warehouse | DRAFT for DBA review, NOT executed by the app.
   Why: spec 07 2.3 / 2.4: staff type the ship time (default now, not in the future) and the received time
   (on or after the ship time, not in the future). ShippedUtc / DeliveredUtc now hold those typed times, so two
   system columns record when the server saved each step; the "who" stays in ShippedByUserId / DeliveredByUserId.
   CHECKs make the "not in the future" rule hold in the database too (1 minute tolerance for clock skew).
   Rollback (DBA only): REVOKE UPDATE (DeliveryRecordedUtc) ...; DROP CONSTRAINT CK_logistics_Shipments_ShipNotFuture,
   CK_logistics_Shipments_DeliveryNotFuture; DROP COLUMN ShipmentRecordedUtc, DeliveryRecordedUtc; DELETE dbo.SchemaVersions WHERE VersionNo = 8. */
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
IF DB_NAME() <> N'DiTakel_Training' THROW 51000, 'Wrong database. Select DiTakel_Training explicitly.', 1;
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = 7) THROW 51002, 'Run version 007 first.', 1;
DECLARE @Version int = 8;
DECLARE @ScriptHash binary(32) = 0xa14884088e568c0041eaa0018fecaef9b02f228055ced5ca4d047299c5b4b3eb;
IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = @Version)
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = @Version AND ScriptHash = @ScriptHash) RETURN;
    THROW 51001, 'Schema version 008 hash mismatch. DBA review required.', 1;
END;

BEGIN TRY
    BEGIN TRANSACTION;
    ALTER TABLE logistics.Shipments ADD ShipmentRecordedUtc datetime2(3) NULL, DeliveryRecordedUtc datetime2(3) NULL;
    EXEC(N'ALTER TABLE logistics.Shipments ADD CONSTRAINT CK_logistics_Shipments_ShipNotFuture CHECK
        (ShipmentRecordedUtc IS NULL OR ShippedUtc <= DATEADD(MINUTE, 1, ShipmentRecordedUtc))');
    EXEC(N'ALTER TABLE logistics.Shipments ADD CONSTRAINT CK_logistics_Shipments_DeliveryNotFuture CHECK
        (DeliveryRecordedUtc IS NULL OR DeliveredUtc <= DATEADD(MINUTE, 1, DeliveryRecordedUtc))');
    GRANT UPDATE (DeliveryRecordedUtc) ON logistics.Shipments TO ditakel_runtime_role;
    INSERT dbo.SchemaVersions(VersionNo,ScriptHash) VALUES(@Version,@ScriptHash);
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
