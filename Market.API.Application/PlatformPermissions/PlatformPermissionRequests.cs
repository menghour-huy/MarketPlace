using Market.Shared.Contracts.PlatformPermissions;
using MediatR;

namespace Market.API.Application.PlatformPermissions;

public sealed record PlatformPermissionResult(int StatusCode, object? Data = null, IReadOnlyList<string>? Errors = null);

public interface IPlatformPermissionManagementService
{
    Task<PlatformPermissionResult> GetRolesAsync(Guid actorId, CancellationToken ct = default);
    Task<PlatformPermissionResult> GetPermissionsAsync(Guid actorId, CancellationToken ct = default);
    Task<PlatformPermissionResult> GetRolePermissionsAsync(Guid actorId, Guid roleId, CancellationToken ct = default);
    Task<PlatformPermissionResult> ReplaceRolePermissionsAsync(Guid actorId, Guid roleId, IReadOnlyCollection<Guid> permissionIds, CancellationToken ct = default);
}

public interface IPlatformPermissionSeeder
{
    Task SeedAsync(CancellationToken cancellationToken = default);
}

public sealed record GetPlatformRoles(Guid ActorId) : IRequest<PlatformPermissionResult>;
public sealed record GetPlatformPermissions(Guid ActorId) : IRequest<PlatformPermissionResult>;
public sealed record GetPlatformRolePermissions(Guid ActorId, Guid RoleId) : IRequest<PlatformPermissionResult>;
public sealed record ReplacePlatformRolePermissions(Guid ActorId, Guid RoleId, ReplaceRolePermissionsRequest Request) : IRequest<PlatformPermissionResult>;

public sealed class PlatformPermissionHandler(IPlatformPermissionManagementService service) :
    IRequestHandler<GetPlatformRoles, PlatformPermissionResult>, IRequestHandler<GetPlatformPermissions, PlatformPermissionResult>,
    IRequestHandler<GetPlatformRolePermissions, PlatformPermissionResult>, IRequestHandler<ReplacePlatformRolePermissions, PlatformPermissionResult>
{
    public Task<PlatformPermissionResult> Handle(GetPlatformRoles r, CancellationToken ct) => service.GetRolesAsync(r.ActorId, ct);
    public Task<PlatformPermissionResult> Handle(GetPlatformPermissions r, CancellationToken ct) => service.GetPermissionsAsync(r.ActorId, ct);
    public Task<PlatformPermissionResult> Handle(GetPlatformRolePermissions r, CancellationToken ct) => service.GetRolePermissionsAsync(r.ActorId, r.RoleId, ct);
    public Task<PlatformPermissionResult> Handle(ReplacePlatformRolePermissions r, CancellationToken ct) => service.ReplaceRolePermissionsAsync(r.ActorId, r.RoleId, r.Request.PermissionIds, ct);
}
