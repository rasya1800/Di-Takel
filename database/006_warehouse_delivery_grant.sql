/* Version 006 | T08 warehouse | DRAFT for DBA review, NOT executed by the app or by Farrel.
   Why: Deliver (SHIPPED -> DELIVERED) must set logistics.Shipments.DeliveredByUserId and DeliveredUtc,
   but 005 grants the runtime role only SELECT, INSERT on logistics.Shipments. Without this grant
   WarehouseDeliver fails at runtime with a permission error.
   Scope: column-level UPDATE on the two delivery columns only. No DDL, no data change.
   Rollback: REVOKE UPDATE (DeliveredByUserId, DeliveredUtc) ON logistics.Shipments FROM ditakel_runtime_role; then delete VersionNo 6 (DBA only). */
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() <> N'DiTakel_Training' THROW 51000, 'Wrong database. Select DiTakel_Training explicitly.', 1;
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = 5) THROW 51002, 'Run version 005 first.', 1;
DECLARE @Version int = 6;
DECLARE @ScriptHash binary(32) = 0xaabd24a8caf0d7e28817e9d7895ac8b69d54b4583eb46753488a7a72a7a66a7f;
IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = @Version)
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = @Version AND ScriptHash = @ScriptHash) RETURN;
    THROW 51001, 'Schema version 006 hash mismatch. DBA review required.', 1;
END;
IF DATABASE_PRINCIPAL_ID(N'ditakel_runtime_role') IS NULL THROW 51005, 'Runtime role missing. Run 005 first.', 1;

BEGIN TRY
    BEGIN TRANSACTION;
    GRANT UPDATE (DeliveredByUserId, DeliveredUtc) ON logistics.Shipments TO ditakel_runtime_role;
    INSERT dbo.SchemaVersions(VersionNo,ScriptHash) VALUES(@Version,@ScriptHash);
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
