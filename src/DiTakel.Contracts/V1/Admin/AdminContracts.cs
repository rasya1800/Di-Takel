namespace DiTakel.Contracts.V1.Admin;

public sealed record AdminUserRow(long UserId, string DisplayName, string MaskedPhone, string RoleCode, bool IsActive,
    long? DealerId, string Version);
public sealed record AdminUserPage(int Total, int Page, int PageSize, IReadOnlyList<AdminUserRow> Items);
public sealed record CreateManagedUser(string Phone, string DisplayName, string RoleCode);
public sealed record UpdateManagedUser(string DisplayName, string RoleCode, bool IsActive, string Version);
public sealed record ManagedUserResult(long UserId, string DisplayName, string MaskedPhone, string RoleCode, bool IsActive, string Version);
public sealed record PermissionEntry(string PermissionCode, string DisplayName, string ModuleCode);
public sealed record AdminRoleAccess(string RoleCode, string DisplayName, bool IsEditable, string Version,
    IReadOnlyList<PermissionEntry> AllPermissions, IReadOnlyList<string> GrantedPermissionCodes);
public sealed record UpdateRoleAccess(IReadOnlyList<string> PermissionCodes, string Version);
