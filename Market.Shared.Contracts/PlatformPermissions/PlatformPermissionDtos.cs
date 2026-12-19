namespace Market.Shared.Contracts.PlatformPermissions;

public sealed record PlatformRoleDto(Guid Id, string Name);
public sealed record PlatformPermissionDto(Guid Id, string Code, string Name, string Module, string? Description, bool IsActive);
public sealed record RolePermissionsDto(PlatformRoleDto Role, IReadOnlyList<PlatformPermissionDto> Permissions);
public sealed record ReplaceRolePermissionsRequest(IReadOnlyCollection<Guid> PermissionIds);

public sealed record CurrentPlatformPermissionsDto(IReadOnlyList<string> PermissionCodes, bool IsSuperAdmin);
