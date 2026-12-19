using System.Security.Claims;
using Market.API.Application.Common.Authorization;
using Market.API.Application.Common.Interfaces;
using Market.API.Application.PlatformPermissions;
using Market.Shared.Contracts.PlatformPermissions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Market.API.Controllers;

[ApiController]
[Route("api/admin/permissions")]
[Authorize]
public sealed class PlatformPermissionsController(IMediator mediator, IPermissionService permissions) : ControllerBase
{
    [HttpGet("current")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Current(CancellationToken ct) =>
        Ok(new { IsSuperAdmin = User.IsInRole(PlatformRoles.SuperAdmin), PermissionCodes = await permissions.GetUserPermissionsAsync(ActorId(), ct) });

    [HttpGet("roles")]
    [Authorize(Roles = PlatformRoles.SuperAdmin)]
    public async Task<IActionResult> Roles(CancellationToken ct) =>
        ToAction(await mediator.Send(new GetPlatformRoles(ActorId()), ct));

    [HttpGet("catalog")]
    [Authorize(Roles = PlatformRoles.SuperAdmin)]
    public async Task<IActionResult> Catalog(CancellationToken ct) =>
        ToAction(await mediator.Send(new GetPlatformPermissions(ActorId()), ct));

    [HttpGet("catalog/groups")]
    [Authorize(Roles = PlatformRoles.SuperAdmin)]
    public async Task<IActionResult> CatalogGroups(CancellationToken ct)
    {
        var result = await mediator.Send(new GetPlatformPermissions(ActorId()), ct);
        if (result.StatusCode != StatusCodes.Status200OK) return ToAction(result);
        if (result.Data is not IEnumerable<PlatformPermissionDto> catalog)
            throw new InvalidOperationException("The platform permission catalog has an invalid response shape.");
        return Ok(catalog.GroupBy(p => p.Module).OrderBy(g => g.Key)
            .Select(g => new { Module = g.Key, Permissions = g.ToArray() }).ToArray());
    }

    [HttpGet("roles/{roleId:guid}")]
    [Authorize(Roles = PlatformRoles.SuperAdmin)]
    public async Task<IActionResult> RolePermissions(Guid roleId, CancellationToken ct) =>
        ToAction(await mediator.Send(new GetPlatformRolePermissions(ActorId(), roleId), ct));

    [HttpPut("roles/{roleId:guid}")]
    [Authorize(Roles = PlatformRoles.SuperAdmin)]
    public async Task<IActionResult> ReplaceRolePermissions(Guid roleId, [FromBody] ReplaceRolePermissionsRequest request, CancellationToken ct) =>
        ToAction(await mediator.Send(new ReplacePlatformRolePermissions(ActorId(), roleId, request), ct));

    private Guid ActorId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ??
        User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : Guid.Empty;

    private IActionResult ToAction(PlatformPermissionResult result) =>
        StatusCode(result.StatusCode, result.StatusCode is >= 200 and < 300 ? result.Data : result.Errors);
}
