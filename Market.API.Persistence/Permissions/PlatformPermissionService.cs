using System.Data;
using Market.API.Application.Common.Authorization;
using Market.API.Application.Common.Interfaces;
using Market.API.Application.PlatformPermissions;
using Market.API.Domain.Permissions;
using Market.API.Persistence.Identity;
using Market.Shared.Contracts.PlatformPermissions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Market.API.Persistence.Permissions;

public sealed class PlatformPermissionService(AppDbContext db, IMemoryCache? cache = null) : IPermissionService, IPlatformPermissionManagementService
{
    private static readonly Guid[] KnownIds = PlatformPermissionCodes.ById.Keys.ToArray();
    private static readonly string[] EditableRoles = ["PLATFORMADMIN", "PLATFORMSUPPORT"];
    private static readonly string[] AllRoles = ["SUPERADMIN", "PLATFORMADMIN", "PLATFORMSUPPORT", "CUSTOMER"];
    private sealed record CachedPermissions(long Revision, string[] Roles, IReadOnlyList<string> Codes);

    private static bool IsKnown(Permission p) => PlatformPermissionCodes.ById.TryGetValue(p.Id, out var code) && code == p.Code;
    private static PlatformPermissionDto ToDto(Permission p) => new(p.Id, p.Code, p.Name, p.Module, p.Description, p.IsActive);
    private static PlatformPermissionResult Forbidden() => new(403, Errors: ["Forbidden."]);
    private static PlatformPermissionResult NotFound() => new(404, Errors: ["Role not found."]);

    private IQueryable<string> ActorRoles(Guid userId) =>
        from user in db.Users.AsNoTracking()
        join ur in db.Set<IdentityUserRole<Guid>>().AsNoTracking() on user.Id equals ur.UserId
        join role in db.Roles.AsNoTracking() on ur.RoleId equals role.Id
        where user.Id == userId && user.IsActive && role.NormalizedName != null
        select role.NormalizedName!;

    public async Task<bool> HasPermissionAsync(Guid userId, string code, CancellationToken cancellationToken = default)
    {
        if (code is null || !PlatformPermissionCodes.ById.Values.Contains(code, StringComparer.Ordinal)) return false;
        return (await GetUserPermissionsAsync(userId, cancellationToken)).Contains(code, StringComparer.Ordinal);
    }

    public async Task<IReadOnlyList<string>> GetUserPermissionsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (cache is null || !db.Database.IsSqlServer())
        {
            var live = await EffectivePermissions(userId).Distinct().ToListAsync(cancellationToken);
            return Array.AsReadOnly(live.Where(IsKnown).Select(p => p.Code).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        }

        var roles = await (from user in db.Users.AsNoTracking()
                           join ur in db.Set<IdentityUserRole<Guid>>().AsNoTracking() on user.Id equals ur.UserId
                           join role in db.Roles.AsNoTracking() on ur.RoleId equals role.Id
                           where user.Id == userId && user.IsActive && role.NormalizedName != null
                           select new { role.Id, Name = role.NormalizedName! }).ToArrayAsync(cancellationToken);
        var signature = roles.Select(r => $"{r.Id:D}:{r.Name}").OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var revision = await db.Database.SqlQueryRaw<long>("SELECT [Version] AS [Value] FROM [core].[tbl_PlatformPermissionRevision] WHERE [Id] = 1")
            .SingleAsync(cancellationToken);
        var key = CacheKey(userId);
        if (cache.TryGetValue(key, out CachedPermissions? cached) && cached is not null &&
            cached.Revision == revision && cached.Roles.SequenceEqual(signature, StringComparer.Ordinal))
            return cached.Codes;

        var isSuper = roles.Any(r => r.Name == "SUPERADMIN");
        var roleIds = roles.Where(r => EditableRoles.Contains(r.Name)).Select(r => r.Id).ToArray();
        var permissions = await db.Permissions.AsNoTracking()
            .Where(p => p.IsActive && KnownIds.Contains(p.Id) &&
                (isSuper || db.RolePermissions.Any(rp => roleIds.Contains(rp.RoleId) && rp.PermissionId == p.Id)))
            .ToListAsync(cancellationToken);
        IReadOnlyList<string> result = Array.AsReadOnly(permissions.Where(IsKnown).Select(p => p.Code).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        cache.Set(key, new CachedPermissions(revision, signature, result), TimeSpan.FromMinutes(5));
        return result;
    }

    public async Task<PlatformPermissionResult> GetRolesAsync(Guid actorId, CancellationToken ct = default)
    {
        if (!await IsSuperAsync(actorId, ct)) return Forbidden();
        var roles = await db.Roles.AsNoTracking().Where(r => r.NormalizedName != null && AllRoles.Contains(r.NormalizedName))
            .Select(r => new PlatformRoleDto(r.Id, r.Name!)).ToListAsync(ct);
        return new(200, roles.OrderBy(r => r.Name).ToArray());
    }

    public async Task<PlatformPermissionResult> GetPermissionsAsync(Guid actorId, CancellationToken ct = default)
    {
        if (!await IsSuperAsync(actorId, ct)) return Forbidden();
        var permissions = await db.Permissions.AsNoTracking().Where(p => KnownIds.Contains(p.Id)).ToListAsync(ct);
        return new(200, permissions.Where(IsKnown).OrderBy(p => p.Code).Select(ToDto).ToArray());
    }

    public async Task<PlatformPermissionResult> GetRolePermissionsAsync(Guid actorId, Guid roleId, CancellationToken ct = default)
    {
        if (!await IsSuperAsync(actorId, ct)) return Forbidden();
        var role = await EditableRoleAsync(roleId, ct);
        if (role is null) return NotFound();
        return new(200, await DetailAsync(role, ct));
    }

    public async Task<PlatformPermissionResult> ReplaceRolePermissionsAsync(Guid actorId, Guid roleId, IReadOnlyCollection<Guid> permissionIds, CancellationToken ct = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        var attempt = 0;
        return await strategy.ExecuteAsync(async () =>
        {
            if (attempt++ > 0) db.ChangeTracker.Clear();
            await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
            if (!await IsSuperAsync(actorId, ct)) return Forbidden();
            var role = await EditableRoleAsync(roleId, ct);
            if (role is null) return NotFound();
            if (permissionIds is null || permissionIds.Count != permissionIds.Distinct().Count() || permissionIds.Any(id => !PlatformPermissionCodes.ById.ContainsKey(id)))
                return new PlatformPermissionResult(400, Errors: ["Invalid permission IDs."]);
            if (await db.Set<IdentityUserRole<Guid>>().AnyAsync(x => x.UserId == actorId && x.RoleId == roleId, ct)) return Forbidden();
            var ids = permissionIds.ToArray();
            var selected = await db.Permissions.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(ct);
            if (selected.Count != ids.Length || selected.Any(p => !p.IsActive || !IsKnown(p)))
                return new PlatformPermissionResult(400, Errors: ["All permissions must be active platform permissions."]);
            var affectedUsers = await db.Set<IdentityUserRole<Guid>>().Where(x => x.RoleId == roleId).Select(x => x.UserId).ToArrayAsync(ct);
            var existing = await db.RolePermissions.Where(x => x.RoleId == roleId && KnownIds.Contains(x.PermissionId)).ToListAsync(ct);
            db.RolePermissions.RemoveRange(existing.Where(x => !ids.Contains(x.PermissionId)));
            var existingIds = existing.Select(x => x.PermissionId).ToHashSet();
            db.RolePermissions.AddRange(ids.Where(id => !existingIds.Contains(id)).Select(id => new RolePermission { RoleId = roleId, PermissionId = id }));
            // A deliberate replacement, including an empty one, takes precedence over startup defaults.
            if (!await db.PlatformPermissionSeeds.AnyAsync(x => x.RoleName == role.NormalizedName, ct))
                db.PlatformPermissionSeeds.Add(new PlatformPermissionSeed { RoleName = role.NormalizedName!, SeededAt = DateTime.UtcNow });
            await db.SaveChangesAsync(ct);
            var detail = await DetailAsync(role, ct);
            if (tx is not null) await tx.CommitAsync(ct);
            if (cache is not null) foreach (var userId in affectedUsers) cache.Remove(CacheKey(userId));
            return new PlatformPermissionResult(200, detail);
        });
    }

    private IQueryable<Permission> EffectivePermissions(Guid userId) =>
        from user in db.Users.AsNoTracking()
                    join ur in db.Set<IdentityUserRole<Guid>>().AsNoTracking() on user.Id equals ur.UserId
                    join role in db.Roles.AsNoTracking() on ur.RoleId equals role.Id
                    from permission in db.Permissions.AsNoTracking()
                    where user.Id == userId && user.IsActive && permission.IsActive && KnownIds.Contains(permission.Id)
                        && (role.NormalizedName == "SUPERADMIN" ||
                            (role.NormalizedName != null && EditableRoles.Contains(role.NormalizedName) &&
                             db.RolePermissions.Any(rp => rp.RoleId == role.Id && rp.PermissionId == permission.Id)))
                    select permission;

    private static string CacheKey(Guid userId) => $"platform-permissions:{userId:D}";
    private Task<bool> IsSuperAsync(Guid id, CancellationToken ct) => ActorRoles(id).AnyAsync(r => r == "SUPERADMIN", ct);
    private Task<ApplicationRole?> EditableRoleAsync(Guid id, CancellationToken ct) => db.Roles.AsNoTracking()
        .SingleOrDefaultAsync(r => r.Id == id && r.NormalizedName != null && EditableRoles.Contains(r.NormalizedName), ct);
    private async Task<RolePermissionsDto> DetailAsync(ApplicationRole role, CancellationToken ct)
    {
        var permissions = await (from p in db.Permissions.AsNoTracking()
                                 join rp in db.RolePermissions.AsNoTracking() on p.Id equals rp.PermissionId
                                 where rp.RoleId == role.Id && KnownIds.Contains(p.Id)
                                 select p).ToListAsync(ct);
        return new(new(role.Id, role.Name!), permissions.Where(IsKnown).OrderBy(p => p.Code).Select(ToDto).ToArray());
    }
}
