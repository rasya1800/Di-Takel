namespace DiTakel.Domain.Modules.Identity;

public sealed class AppRole
{
    public string RoleCode { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsSystem { get; set; }
    public long? UpdatedByUserId { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AccessRight
{
    public string PermissionCode { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string ModuleCode { get; set; } = "";
}

public sealed class RolePermissionGrant
{
    public string RoleCode { get; set; } = "";
    public string PermissionCode { get; set; } = "";
    public bool IsAllowed { get; set; }
    public long UpdatedByUserId { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
