using Market.Client.API.Admin;
using Market.Client.Filters;
using Market.Client.Models.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Market.Client.Controllers;

[Authorize(Roles = "SuperAdmin")]
[TypeFilter(typeof(AdminAccessFilter))]
[Route("admin/permissions")]
public sealed class PermissionsController(IAdminApiClient api) : Controller
{
    private static bool Editable(PermissionRole? role) => role is not null && role.Id != Guid.Empty &&
        (role.Name == "PlatformAdmin" || role.Name == "PlatformSupport");

    private async Task<bool> IsSuperAdmin() =>
        (await CurrentPermissionContext.GetAsync(HttpContext, api)).Data?.IsSuperAdmin == true;

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (!await IsSuperAdmin()) return Forbid();
        var result = await api.GetPermissionRolesAsync(ct);
        return View(new PermissionRolesViewModel
        {
            Roles = result.Data?.Where(Editable).ToList() ?? [],
            Error = result.Error,
            Notice = TempData["PermissionNotice"] as string
        });
    }

    [HttpGet("roles/{roleId:guid}")]
    public async Task<IActionResult> Edit(Guid roleId, CancellationToken ct)
    {
        if (!await IsSuperAdmin()) return Forbid();
        return View(await Load(roleId, ct));
    }

    [HttpPost("roles/{roleId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid roleId, List<Guid>? permissionIds, bool confirmed, CancellationToken ct)
    {
        if (!await IsSuperAdmin()) return Forbid();
        var model = await Load(roleId, ct);
        if (!model.CanSubmit) return View(model);
        permissionIds ??= [];
        var available = model.Catalog.Where(p => p.IsActive == true).Select(p => p.Id).ToHashSet();
        if (!confirmed || !ModelState.IsValid || permissionIds.Distinct().Count() != permissionIds.Count || permissionIds.Any(id => !available.Contains(id)))
        {
            model.Error = "The selection is invalid. Reload the page and try again.";
            model.Selected = permissionIds.ToHashSet();
            return View(model);
        }
        var result = await api.ReplaceRolePermissionsAsync(roleId, permissionIds, ct);
        if (!result.Succeeded)
        {
            model.Selected = permissionIds.ToHashSet();
            model.Error = result.Error ?? "The permissions could not be saved. Check the role before retrying.";
            return View(model);
        }
        TempData["PermissionNotice"] = "Role permissions updated.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<EditPermissionsViewModel> Load(Guid roleId, CancellationToken ct)
    {
        var role = await api.GetRolePermissionsAsync(roleId, ct);
        if (!role.Succeeded) return new() { Error = role.Error ?? "Could not load role permissions." };
        if (!Editable(role.Data?.Role) || role.Data!.Role!.Id != roleId || role.Data.Permissions is null)
            return new() { Error = "This role cannot be edited or the API response is invalid." };
        var catalog = await api.GetPermissionCatalogAsync(ct);
        if (!catalog.Succeeded || catalog.Data is null)
            return new() { Role = role.Data.Role, Error = catalog.Error ?? "Could not load the permission catalog." };
        var items = catalog.Data;
        var assigned = role.Data.Permissions;
        if (items.Any(p => p.Id == Guid.Empty || p.IsActive is null || string.IsNullOrWhiteSpace(p.Code) || string.IsNullOrWhiteSpace(p.Module)) ||
            items.Select(p => p.Id).Distinct().Count() != items.Count ||
            assigned.Any(p => !items.Any(c => c.Id == p.Id && c.IsActive == true)))
            return new() { Role = role.Data.Role, Error = "The permission catalog or current assignment is incomplete. No changes can be saved." };
        return new() { Role = role.Data.Role, Catalog = items.Where(p => p.IsActive == true).ToList(), Selected = assigned.Select(p => p.Id).ToHashSet(), CanSubmit = true };
    }
}
