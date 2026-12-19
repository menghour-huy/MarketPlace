using System.Data;
using Market.API.Application.Common.Authorization;
using Market.API.Application.PlatformPermissions;
using Market.API.Domain.Permissions;
using Microsoft.EntityFrameworkCore;

namespace Market.API.Persistence.Permissions;

public sealed class PlatformPermissionSeeder(AppDbContext db) : IPlatformPermissionSeeder
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        foreach (var roleName in new[] { "PLATFORMADMIN", "PLATFORMSUPPORT" })
        {
            var strategy = db.Database.CreateExecutionStrategy();
            var attempt = 0;
            await strategy.ExecuteAsync(async () =>
            {
                if (attempt++ > 0) db.ChangeTracker.Clear();
                await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken) : null;
                var role = await db.Roles.AsNoTracking().SingleOrDefaultAsync(r => r.NormalizedName == roleName, cancellationToken);
                if (role is null || await db.PlatformPermissionSeeds.AnyAsync(s => s.RoleName == roleName, cancellationToken)) return;
                // Preserve any grants already configured before the seeder first runs.
                if (!await db.RolePermissions.AnyAsync(p => p.RoleId == role.Id, cancellationToken))
                {
                    var admin = new[] { PlatformPermissionCodes.DashboardView, PlatformPermissionCodes.RolesView, PlatformPermissionCodes.RolesAssign };
                    var support = new[] { PlatformPermissionCodes.DashboardView, PlatformPermissionCodes.UsersView,
                        PlatformPermissionCodes.StoresView, PlatformPermissionCodes.OrdersView,
                        PlatformPermissionCodes.SupportView, PlatformPermissionCodes.SupportManage };
                    var ids = PlatformPermissionCodes.ById.Where(x => roleName == "PLATFORMADMIN"
                        ? admin.Contains(x.Value, StringComparer.Ordinal) || new[] { "users.", "stores.", "products.", "orders.", "support." }.Any(prefix => x.Value.StartsWith(prefix, StringComparison.Ordinal))
                        : support.Contains(x.Value, StringComparer.Ordinal)).Select(x => x.Key).ToArray();
                    var permissions = await db.Permissions.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken);
                    if (permissions.Count != ids.Length || permissions.Any(p => !PlatformPermissionCodes.ById.TryGetValue(p.Id, out var code) || code != p.Code))
                        throw new InvalidOperationException("Platform permission catalog is missing or invalid; default grants were not seeded.");
                    db.RolePermissions.AddRange(permissions.Where(p => p.IsActive).Select(p => new RolePermission { RoleId = role.Id, PermissionId = p.Id }));
                }
                db.PlatformPermissionSeeds.Add(new PlatformPermissionSeed { RoleName = roleName, SeededAt = DateTime.UtcNow });
                await db.SaveChangesAsync(cancellationToken);
                if (tx is not null) await tx.CommitAsync(cancellationToken);
            });
        }
    }
}
