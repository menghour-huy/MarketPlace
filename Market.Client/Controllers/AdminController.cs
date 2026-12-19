using Market.Client.API.Admin;
using Market.Client.Filters;
using Market.Client.Models.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Market.Client.Controllers;

[Authorize(Roles = "SuperAdmin,PlatformAdmin,PlatformSupport")]
[TypeFilter(typeof(AdminAccessFilter))]
[Route("admin")]
public sealed class AdminController(IAdminApiClient api) : BaseController
{
    [HttpGet("")]
    public async Task<IActionResult> Index() => View((await CurrentPermissionContext.GetAsync(HttpContext, api)).Data);

    [HttpGet("users")]
    public Task<IActionResult> Users(int page = 1, int pageSize = 20, string? search = null, string? role = null, string? status = null, string sortBy = "Name", bool descending = false, CancellationToken cancellationToken = default) =>
        List(page, pageSize, search, role, status, sortBy, descending, false, cancellationToken);

    [HttpGet("support")]
    public Task<IActionResult> Support(int page = 1, int pageSize = 20, string? search = null, string? status = null, string sortBy = "Name", bool descending = false, CancellationToken cancellationToken = default) =>
        List(page, pageSize, search, "PlatformSupport", status, sortBy, descending, true, cancellationToken);

    private async Task<IActionResult> List(int page, int pageSize, string? search, string? role, string? status, string sortBy, bool descending, bool supportOnly, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        role = AdminRoles.All.FirstOrDefault(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase));
        status = new[] { "Active", "Inactive" }.FirstOrDefault(s => string.Equals(s, status, StringComparison.OrdinalIgnoreCase));
        sortBy = string.Equals(sortBy, "CreatedAt", StringComparison.OrdinalIgnoreCase) ? "CreatedAt" : "Name";
        var query = new AdminUserQuery(page, pageSize, search?.Trim(), role, status, sortBy, descending);
        var result = await api.GetUsersAsync(query, cancellationToken);
        return View("Users", new UserListViewModel { Query = query, Page = result.Data, Error = result.Error, SupportOnly = supportOnly });
    }

    [HttpGet("users/{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var model = await LoadDetails(id, cancellationToken);
        model.Error = TempData["AdminError"] as string ?? model.Error;
        model.Notice = TempData["AdminNotice"] as string;
        return View(model);
    }

    [HttpPost("users/{id:guid}/profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(Guid id, [Bind(Prefix = "Profile")] ProfileInput profile, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            var model = await LoadDetails(id, cancellationToken);
            model.Profile = profile;
            return View("Details", model);
        }
        var result = await api.UpdateProfileAsync(id, new(profile.FullName, profile.Email, profile.UserName), cancellationToken);
        if (!result.Succeeded)
        {
            var model = await LoadDetails(id, cancellationToken);
            model.Profile = profile;
            model.Error = result.Error ?? model.Error;
            return View("Details", model);
        }
        TempData["AdminNotice"] = "Profile updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("users/{id:guid}/status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Status(Guid id, bool? isActive, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || isActive is null) return BadRequest();
        var result = await api.UpdateStatusAsync(id, isActive.Value, cancellationToken);
        TempData[result.Succeeded ? "AdminNotice" : "AdminError"] = result.Succeeded ? "Status updated." : result.Error ?? "Status update failed.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("users/{id:guid}/roles")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Role(Guid id, string? role, bool? assign, CancellationToken cancellationToken)
    {
        var allowedRole = AdminRoles.All.FirstOrDefault(r => string.Equals(r, role, StringComparison.Ordinal));
        if (!ModelState.IsValid || allowedRole is null || assign is null) return BadRequest();
        var result = await api.ChangeRoleAsync(id, allowedRole, assign.Value, cancellationToken);
        TempData[result.Succeeded ? "AdminNotice" : "AdminError"] = result.Succeeded ? "Role updated." : result.Error ?? "Role update failed.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<UserDetailsViewModel> LoadDetails(Guid id, CancellationToken cancellationToken)
    {
        var result = await api.GetUserAsync(id, cancellationToken);
        var user = result.Data;
        return new UserDetailsViewModel
        {
            User = user,
            Permissions = (await CurrentPermissionContext.GetAsync(HttpContext, api)).Data,
            Error = result.Error,
            Profile = user is null ? new() : new() { FullName = user.FullName, Email = user.Email, UserName = user.UserName }
        };
    }
}
