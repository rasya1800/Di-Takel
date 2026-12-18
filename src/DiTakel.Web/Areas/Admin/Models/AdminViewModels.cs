using System.ComponentModel.DataAnnotations;
using DiTakel.Contracts.V1.Admin;

namespace DiTakel.Web.Areas.Admin.Models;

public sealed record AdminUsersViewModel(AdminUserPage Page, string? Query, string? Message);
public sealed class CreateUserInput
{
    [Required, RegularExpression(@"^\+[1-9][0-9]{7,14}$")] public string Phone { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 2)] public string DisplayName { get; set; } = "";
    [Required, RegularExpression("^(SALES_ADMIN|WAREHOUSE)$")] public string RoleCode { get; set; } = "SALES_ADMIN";
}
public sealed class UpdateUserInput
{
    public long UserId { get; set; }
    [Required, StringLength(100, MinimumLength = 2)] public string DisplayName { get; set; } = "";
    [Required, RegularExpression("^(SALES_ADMIN|WAREHOUSE|ADMIN)$")] public string RoleCode { get; set; } = "";
    public bool IsActive { get; set; }
    [Required] public string Version { get; set; } = "";
}
public sealed record AdminUsersPageModel(AdminUserPage Page, IReadOnlyList<UpdateUserInput> Users, CreateUserInput NewUser, string? Query, long CurrentUserId, string? Message);
public sealed record AdminAccessPageModel(IReadOnlyList<AdminRoleAccess> Roles, string? Message);
public sealed class UpdateRoleInput
{
    [Required] public string Version { get; set; } = "";
    public List<string> PermissionCodes { get; set; } = [];
}
