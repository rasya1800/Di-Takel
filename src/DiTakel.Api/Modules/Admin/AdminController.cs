using System.Text.RegularExpressions;
using DiTakel.Application.Modules.Identity;
using DiTakel.Contracts.V1.Admin;
using DiTakel.Contracts.V1.Common;
using DiTakel.Domain.Modules.Audit;
using DiTakel.Domain.Modules.Identity;
using DiTakel.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DiTakel.Api.Modules.Admin;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Policy = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminController(DiTakelDbContext db, ICurrentActor actor) : ControllerBase
{
    private static readonly Regex PhonePattern = new(@"^\+[1-9][0-9]{7,14}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly HashSet<string> AssignableRoles = ["SALES_ADMIN", "WAREHOUSE"];

    [HttpGet("users"), Authorize(Policy = "AdminUsersView")]
    public async Task<IActionResult> Users([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (page is < 1 or > 10000 || pageSize is not (10 or 20 or 50 or 100) || q?.Length > 100) return BadRequest();
        var users = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            users = users.Where(x => x.DisplayName.Contains(term) || x.Phone.EndsWith(term));
        }
        var total = await users.CountAsync(ct);
        var items = await users.OrderBy(x => x.DisplayName).ThenBy(x => x.UserId).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new { x.UserId, x.DisplayName, x.Phone, x.RoleCode, x.IsActive, x.DealerId, x.RowVersion }).ToListAsync(ct);
        return Ok(new AdminUserPage(total, page, pageSize, items.Select(x => new AdminUserRow(x.UserId, x.DisplayName,
            MaskPhone(x.Phone), x.RoleCode, x.IsActive, x.DealerId, Convert.ToBase64String(x.RowVersion))).ToList()));
    }

    [HttpPost("users"), Authorize(Policy = "AdminUsersManage")]
    public async Task<IActionResult> CreateUser([FromBody] CreateManagedUser request, CancellationToken ct)
    {
        if (request is null || !PhonePattern.IsMatch(request.Phone) || !ValidName(request.DisplayName) || !AssignableRoles.Contains(request.RoleCode))
            return BadRequest(new Problem("about:blank", "Data pengguna tidak valid", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier));
        if (await db.Users.AnyAsync(x => x.Phone == request.Phone, ct)) return Conflict(new Problem("about:blank", "Nomor pengguna sudah terdaftar", 409, "DUPLICATE_USER", HttpContext.TraceIdentifier));
        var user = new User { Phone = request.Phone, DisplayName = request.DisplayName.Trim(), RoleCode = request.RoleCode, IsActive = true, CreatedUtc = DateTime.UtcNow };
        db.Users.Add(user);
        db.AuditEvents.Add(Audit("ADMIN_USER_CREATE", user.RoleCode, "SUCCESS"));
        await db.SaveChangesAsync(ct);
        return Created($"/api/v1/admin/users/{user.UserId}", new ManagedUserResult(user.UserId, user.DisplayName, MaskPhone(user.Phone), user.RoleCode, user.IsActive, Convert.ToBase64String(user.RowVersion)));
    }

    [HttpPut("users/{id:long}"), Authorize(Policy = "AdminUsersManage")]
    public async Task<IActionResult> UpdateUser(long id, [FromBody] UpdateManagedUser request, CancellationToken ct)
    {
        if (id < 1 || request is null || !ValidName(request.DisplayName) || !TryVersion(request.Version, out var version)) return BadRequest();
        if (id == actor.UserId) return StatusCode(403, new Problem("about:blank", "Admin tidak dapat mengubah akun sendiri", 403, "SELF_ADMIN_CHANGE_DENIED", HttpContext.TraceIdentifier));
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var user = await db.Users.SingleOrDefaultAsync(x => x.UserId == id, ct);
        if (user is null) return NotFound();
        if (user.RoleCode == "ADMIN")
        {
            if (request.RoleCode != "ADMIN" || user.IsActive && !request.IsActive && await db.Users.CountAsync(x => x.RoleCode == "ADMIN" && x.IsActive, ct) <= 1)
                return Conflict(new Problem("about:blank", "Role Admin dilindungi dan Admin aktif terakhir tidak dapat dinonaktifkan", 409, "LAST_ADMIN_PROTECTED", HttpContext.TraceIdentifier));
        }
        else if (user.RoleCode == "DEALER" || request.RoleCode == "DEALER" || request.RoleCode == "ADMIN" || !AssignableRoles.Contains(request.RoleCode))
            return BadRequest(new Problem("about:blank", "Role akun ini tidak dapat diubah melalui modul Admin", 400, "ROLE_ASSIGNMENT_INVALID", HttpContext.TraceIdentifier));

        db.Entry(user).Property(x => x.RowVersion).OriginalValue = version;
        user.DisplayName = request.DisplayName.Trim(); user.RoleCode = request.RoleCode; user.IsActive = request.IsActive;
        db.AuditEvents.Add(Audit("ADMIN_USER_UPDATE", id.ToString(System.Globalization.CultureInfo.InvariantCulture), "SUCCESS"));
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict(new Problem("about:blank", "Data pengguna berubah; muat ulang lalu coba lagi", 409, "CONCURRENCY_CONFLICT", HttpContext.TraceIdentifier)); }
        return Ok(new ManagedUserResult(user.UserId, user.DisplayName, MaskPhone(user.Phone), user.RoleCode, user.IsActive, Convert.ToBase64String(user.RowVersion)));
    }

    [HttpGet("roles"), Authorize(Policy = "AdminRbacView")]
    public async Task<IActionResult> Roles(CancellationToken ct)
    {
        var permissions = await db.Permissions.AsNoTracking().OrderBy(x => x.ModuleCode).ThenBy(x => x.PermissionCode)
            .Select(x => new PermissionEntry(x.PermissionCode, x.DisplayName, x.ModuleCode)).ToListAsync(ct);
        var roles = await db.Roles.AsNoTracking().OrderBy(x => x.RoleCode).Select(x => new
        { x.RoleCode, x.DisplayName, x.RowVersion, Granted = db.RolePermissions.Where(p => p.RoleCode == x.RoleCode && p.IsAllowed).Select(p => p.PermissionCode).ToList() }).ToListAsync(ct);
        return Ok(roles.Select(role => new AdminRoleAccess(role.RoleCode, role.DisplayName, role.RoleCode != "ADMIN",
            Convert.ToBase64String(role.RowVersion), permissions, role.Granted)).ToList());
    }

    [HttpPut("roles/{roleCode}/permissions"), Authorize(Policy = "AdminRbacManage")]
    public async Task<IActionResult> UpdateRolePermissions(string roleCode, [FromBody] UpdateRoleAccess request, CancellationToken ct)
    {
        roleCode = roleCode.ToUpperInvariant();
        if (request is null || roleCode == "ADMIN" || !TryVersion(request.Version, out var version) || request.PermissionCodes is null || request.PermissionCodes.Count > 100)
            return BadRequest(new Problem("about:blank", "Role atau permission tidak dapat diubah", 400, "INVALID_REQUEST", HttpContext.TraceIdentifier));
        var grants = request.PermissionCodes.Distinct(StringComparer.Ordinal).ToArray();
        if (grants.Length != request.PermissionCodes.Count || await db.Permissions.CountAsync(x => grants.Contains(x.PermissionCode), ct) != grants.Length)
            return BadRequest(new Problem("about:blank", "Daftar permission tidak valid", 400, "INVALID_PERMISSION", HttpContext.TraceIdentifier));
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var role = await db.Roles.SingleOrDefaultAsync(x => x.RoleCode == roleCode, ct);
        if (role is null) return NotFound();
        db.Entry(role).Property(x => x.RowVersion).OriginalValue = version;
        role.UpdatedByUserId = actor.UserId; role.UpdatedUtc = DateTime.UtcNow;
        var prior = await db.RolePermissions.Where(x => x.RoleCode == roleCode).ToListAsync(ct);
        foreach (var current in prior)
        {
            if (grants.Contains(current.PermissionCode, StringComparer.Ordinal))
            {
                current.IsAllowed = true; current.UpdatedByUserId = actor.UserId; current.UpdatedUtc = role.UpdatedUtc;
            }
            else db.RolePermissions.Remove(current);
        }
        var priorCodes = prior.Select(x => x.PermissionCode).ToHashSet(StringComparer.Ordinal);
        foreach (var permission in grants.Where(code => !priorCodes.Contains(code)))
            db.RolePermissions.Add(new RolePermissionGrant { RoleCode = roleCode, PermissionCode = permission, IsAllowed = true, UpdatedByUserId = actor.UserId, UpdatedUtc = role.UpdatedUtc });
        db.AuditEvents.Add(Audit("ADMIN_RBAC_UPDATE", roleCode, "SUCCESS"));
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict(new Problem("about:blank", "Matriks akses berubah; muat ulang lalu coba lagi", 409, "CONCURRENCY_CONFLICT", HttpContext.TraceIdentifier)); }
        return Ok(new { roleCode, permissions = grants, version = Convert.ToBase64String(role.RowVersion) });
    }

    private AuditEvent Audit(string eventCode, string? resourceId, string outcome) => new()
    {
        ActorUserId = actor.UserId, EventCode = eventCode, ResourceType = "AccessControl", ResourceId = resourceId,
        Outcome = outcome, CorrelationId = HttpContext.TraceIdentifier, CreatedUtc = DateTime.UtcNow
    };
    private static bool ValidName(string value) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 100;
    private static bool TryVersion(string value, out byte[] bytes)
    {
        try { bytes = Convert.FromBase64String(value); return bytes.Length == 8; }
        catch (FormatException) { bytes = []; return false; }
    }
    private static string MaskPhone(string phone) => new string('•', Math.Max(0, phone.Length - 4)) + phone[^4..];
}
