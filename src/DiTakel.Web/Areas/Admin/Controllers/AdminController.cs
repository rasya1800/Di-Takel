using DiTakel.Contracts.V1.Admin;
using DiTakel.Contracts.V1.Auth;
using DiTakel.Web.Areas.Admin.Models;
using DiTakel.Web.Clients;
using DiTakel.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace DiTakel.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Route("admin")]
public sealed class AdminController(DiTakelApiClient api) : Controller
{
    [HttpGet("users")]
    public async Task<IActionResult> Users(string? q, int page = 1, CancellationToken ct = default)
    {
        if (!Allowed("admin.users.view")) return Denied();
        var query = CleanQuery(q);
        var result = await api.AdminUsersAsync(Bearer(), query, Math.Clamp(page, 1, 10000), 20, ct);
        if (result is null) return StatusCode(503);
        return View("Users", new AdminUsersPageModel(result,
            result.Items.Select(x => new UpdateUserInput { UserId = x.UserId, DisplayName = x.DisplayName, RoleCode = x.RoleCode, IsActive = x.IsActive, Version = x.Version }).ToList(),
            new CreateUserInput(), query, (HttpContext.Items["DiTakel.Actor"] as Actor)?.UserId ?? 0, TempData["AdminMessage"]?.ToString()));
    }

    [HttpPost("users/create")]
    public async Task<IActionResult> CreateUser(CreateUserInput input, CancellationToken ct)
    {
        if (!Allowed("admin.users.manage")) return Denied();
        if (!ModelState.IsValid) return await Users(null, 1, ct);
        var result = await api.AdminCreateUserAsync(Bearer(), new CreateManagedUser(input.Phone.Trim(), input.DisplayName.Trim(), input.RoleCode), ct);
        TempData["AdminMessage"] = result is null ? "Pengguna tidak dapat dibuat. Periksa nomor yang mungkin sudah terdaftar." : "Pengguna berhasil dibuat.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost("users/{id:long}/update")]
    public async Task<IActionResult> UpdateUser(long id, UpdateUserInput input, CancellationToken ct)
    {
        if (!Allowed("admin.users.manage")) return Denied();
        if (id != input.UserId || !ModelState.IsValid) return BadRequest();
        var result = await api.AdminUpdateUserAsync(Bearer(), id, new UpdateManagedUser(input.DisplayName.Trim(), input.RoleCode, input.IsActive, input.Version), ct);
        TempData["AdminMessage"] = result is null ? "Perubahan ditolak atau data sudah berubah; muat ulang sebelum mencoba lagi." : "Pengguna berhasil diperbarui.";
        return RedirectToAction(nameof(Users));
    }

    [HttpGet("access")]
    public async Task<IActionResult> Access(CancellationToken ct)
    {
        if (!Allowed("admin.rbac.view")) return Denied();
        var roles = await api.AdminRolesAsync(Bearer(), ct);
        if (roles is null) return StatusCode(503);
        return View("Access", new AdminAccessPageModel(roles, TempData["AdminMessage"]?.ToString()));
    }

    [HttpPost("access/{roleCode}/update")]
    public async Task<IActionResult> UpdateAccess(string roleCode, UpdateRoleInput input, CancellationToken ct)
    {
        if (!Allowed("admin.rbac.manage")) return Denied();
        if (!ModelState.IsValid || roleCode.Equals("ADMIN", StringComparison.OrdinalIgnoreCase)) return BadRequest();
        var saved = await api.AdminUpdateRoleAsync(Bearer(), roleCode, new UpdateRoleAccess(input.PermissionCodes, input.Version), ct);
        TempData["AdminMessage"] = saved ? "Matriks akses diperbarui." : "Perubahan akses ditolak atau data berubah; muat ulang halaman.";
        return RedirectToAction(nameof(Access));
    }

    private bool Allowed(string permission) => HttpContext.Items["DiTakel.Actor"] is Actor { Role: "ADMIN" } && User.HasClaim("permission", permission);
    private IActionResult Denied() => HttpContext.Items["DiTakel.Actor"] is null ? Redirect("/auth/login") : StatusCode(403);
    private string Bearer() => ((SessionTicketVault.Ticket)HttpContext.Items["DiTakel.Ticket"]!).AccessToken!;
    private static string? CleanQuery(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(value.Trim().Length, 100)];
}
