using System.Security.Claims;
using Market.API.Application.Admin.Users;
using Market.API.Application.Common.Authorization;
using Market.Shared.Contracts.Admin;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Market.API.Controllers;

[ApiController]
[Route("api/admin/users")]
[Authorize]
public sealed class AdminUsersController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = PlatformPermissionCodes.UsersView)]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null, [FromQuery] string? role = null, [FromQuery] string? status = null,
        [FromQuery] string? sortBy = null, [FromQuery] bool descending = false, CancellationToken ct = default) =>
        ToAction(await mediator.Send(new ListAdminUsers(ActorId(), page, pageSize, search, role, status, sortBy, descending), ct));

    [HttpGet("{id:guid}")]
    [Authorize(Policy = PlatformPermissionCodes.UsersView)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        ToAction(await mediator.Send(new GetAdminUser(ActorId(), id), ct));

    [HttpPut("{id:guid}/profile")]
    [Authorize(Policy = PlatformPermissionCodes.UsersUpdate)]
    public async Task<IActionResult> UpdateProfile(Guid id, [FromBody] UpdateAdminUserProfileRequest request, CancellationToken ct) =>
        ToAction(await mediator.Send(new UpdateAdminUserProfile(ActorId(), id, request), ct));

    [HttpPut("{id:guid}/status")]
    [Authorize(Policy = PlatformPermissionCodes.UsersDeactivate)]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateAdminUserStatusRequest request, CancellationToken ct) =>
        ToAction(await mediator.Send(new UpdateAdminUserStatus(ActorId(), id, request), ct));

    [HttpPut("{id:guid}/roles/{role}")]
    [Authorize(Policy = PlatformPermissionCodes.RolesAssign)]
    public async Task<IActionResult> AssignRole(Guid id, string role, CancellationToken ct) =>
        ToAction(await mediator.Send(new ChangeAdminUserRole(ActorId(), id, role, true), ct));

    [HttpDelete("{id:guid}/roles/{role}")]
    [Authorize(Policy = PlatformPermissionCodes.RolesAssign)]
    public async Task<IActionResult> RemoveRole(Guid id, string role, CancellationToken ct) =>
        ToAction(await mediator.Send(new ChangeAdminUserRole(ActorId(), id, role, false), ct));

    private Guid ActorId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ??
        User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : Guid.Empty;

    private IActionResult ToAction(AdminResult result) =>
        StatusCode(result.StatusCode, result.StatusCode is >= 200 and < 300 ? result.Data : result.Errors);
}
