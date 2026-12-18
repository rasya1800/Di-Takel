/* Runtime grants for the Admin module. DBA review/execute after version 009. */
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() <> N'DiTakel_Training' THROW 51000, 'Wrong database. Select DiTakel_Training explicitly.', 1;
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = 9)
    THROW 51002, 'Run version 009 first.', 1;
IF DATABASE_PRINCIPAL_ID(N'ditakel_runtime_role') IS NULL
    THROW 51005, 'Run database/005_permissions.sql and provision runtime principal first.', 1;
DECLARE @Version int = 10;
DECLARE @ScriptHash binary(32) = 0x4882eaae4c6507cdc0a1793f095d4ebc4829e69462a1203bb1ca5f1ea5d5ee8a;
IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = @Version)
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNo = @Version AND ScriptHash = @ScriptHash) RETURN;
    THROW 51001, 'Schema version 010 hash mismatch. DBA review required.', 1;
END;

BEGIN TRY
    BEGIN TRANSACTION;
    GRANT SELECT, INSERT ON auth.Users TO ditakel_runtime_role;
    GRANT UPDATE (DisplayName, RoleCode, IsActive) ON auth.Users TO ditakel_runtime_role;
    GRANT SELECT ON auth.Roles TO ditakel_runtime_role;
    GRANT UPDATE (UpdatedByUserId, UpdatedUtc) ON auth.Roles TO ditakel_runtime_role;
    GRANT SELECT ON auth.Permissions TO ditakel_runtime_role;
    GRANT SELECT, INSERT, UPDATE, DELETE ON auth.RolePermissions TO ditakel_runtime_role;
    INSERT dbo.SchemaVersions(VersionNo,ScriptHash) VALUES(@Version,@ScriptHash);
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
