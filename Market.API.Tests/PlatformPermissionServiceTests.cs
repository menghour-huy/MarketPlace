using Market.API.Application.Common.Authorization;
using Market.API.Domain.Permissions;
using Market.API.Domain.Stores;
using Market.API.Persistence;
using Market.API.Persistence.Identity;
using Market.API.Persistence.Permissions;
using Market.Shared.Contracts.PlatformPermissions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;

namespace Market.API.Tests;

public class PlatformPermissionServiceTests
{
    private static AppDbContext CreateDb()
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Database.EnsureCreated();
        return db;
    }

    private static (ApplicationUser user, ApplicationRole role) AddRole(AppDbContext db, string name, bool active = true)
    {
        var role = new ApplicationRole { Id = Guid.NewGuid(), Name = name, NormalizedName = name.ToUpperInvariant() };
        var user = new ApplicationUser { FullName = name, UserName = name, IsActive = active };
        db.Roles.Add(role); db.Users.Add(user);
        db.Set<IdentityUserRole<Guid>>().Add(new() { UserId = user.Id, RoleId = role.Id });
        db.SaveChanges();
        return (user, role);
    }

    [Fact]
    public async Task Permissions_AreLiveLimitedToPlatformAndDenyUnknownCodes()
    {
        using var db = CreateDb();
        var (admin, role) = AddRole(db, PlatformRoles.PlatformAdmin);
        var (super, _) = AddRole(db, PlatformRoles.SuperAdmin);
        var (customer, customerRole) = AddRole(db, PlatformRoles.Customer);
        var view = PlatformPermissionCodes.ById.Single(x => x.Value == PlatformPermissionCodes.UsersView).Key;
        var store = db.Permissions.Single(p => p.Code == "staff.view").Id;
        db.RolePermissions.AddRange(new RolePermission { RoleId = role.Id, PermissionId = view },
            new RolePermission { RoleId = role.Id, PermissionId = store },
            new RolePermission { RoleId = customerRole.Id, PermissionId = view });
        await db.SaveChangesAsync();
        var service = new PlatformPermissionService(db);
        Assert.True(await service.HasPermissionAsync(admin.Id, PlatformPermissionCodes.UsersView));
        Assert.False(await service.HasPermissionAsync(admin.Id, "staff.view"));
        Assert.False(await service.HasPermissionAsync(super.Id, "staff.view"));
        Assert.Empty(await service.GetUserPermissionsAsync(customer.Id));
        string[] expected = ["dashboard.view", "users.view", "users.create", "users.update", "users.deactivate",
            "roles.view", "roles.create", "roles.update", "roles.delete", "roles.assign",
            "stores.view", "stores.create", "stores.update", "stores.delete", "products.view", "products.manage",
            "orders.view", "orders.manage", "support.view", "support.manage", "settings.view", "settings.manage"];
        Assert.Equal(expected.OrderBy(x => x), (await service.GetUserPermissionsAsync(super.Id)).OrderBy(x => x));
        Assert.Equal(expected.OrderBy(x => x), PlatformPermissionCodes.ById.Values.OrderBy(x => x));
        db.Permissions.Single(p => p.Id == view).IsActive = false;
        await db.SaveChangesAsync();
        Assert.False(await service.HasPermissionAsync(admin.Id, PlatformPermissionCodes.UsersView));
        Assert.False(await service.HasPermissionAsync(super.Id, PlatformPermissionCodes.UsersView));
        admin.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Empty(await service.GetUserPermissionsAsync(admin.Id));
    }

    [Fact]
    public async Task Seeder_WaitsForRoles_AndNeverRestoresCustomizedGrants()
    {
        using var db = CreateDb();
        var seeder = new PlatformPermissionSeeder(db);
        await seeder.SeedAsync();
        Assert.Empty(db.PlatformPermissionSeeds);
        var (_, role) = AddRole(db, PlatformRoles.PlatformAdmin);
        await seeder.SeedAsync();
        var adminCodes = (from grant in db.RolePermissions join permission in db.Permissions on grant.PermissionId equals permission.Id
                          where grant.RoleId == role.Id select permission.Code).ToArray();
        Assert.Equal(new[] { "dashboard.view", "users.view", "users.create", "users.update", "users.deactivate", "roles.view", "roles.assign", "stores.view", "stores.create", "stores.update", "stores.delete", "products.view", "products.manage", "orders.view", "orders.manage", "support.view", "support.manage" }.OrderBy(x => x), adminCodes.OrderBy(x => x));
        db.RolePermissions.RemoveRange(db.RolePermissions.Where(r => r.RoleId == role.Id));
        await db.SaveChangesAsync();
        await seeder.SeedAsync();
        Assert.Empty(db.RolePermissions.Where(r => r.RoleId == role.Id));
        var (_, support) = AddRole(db, PlatformRoles.PlatformSupport);
        await seeder.SeedAsync();
        var supportCodes = (from grant in db.RolePermissions join permission in db.Permissions on grant.PermissionId equals permission.Id
                            where grant.RoleId == support.Id select permission.Code).ToArray();
        Assert.Equal(new[] { "dashboard.view", "users.view", "stores.view", "orders.view", "support.view", "support.manage" }.OrderBy(x => x), supportCodes.OrderBy(x => x));
    }

    [Fact]
    public async Task Replace_RequiresActiveSuperadmin_ProtectsSelf_AndValidatesAtomically()
    {
        using var db = CreateDb();
        var (super, _) = AddRole(db, PlatformRoles.SuperAdmin);
        var (admin, adminRole) = AddRole(db, PlatformRoles.PlatformAdmin);
        var service = new PlatformPermissionService(db);
        var view = PlatformPermissionCodes.ById.Single(x => x.Value == PlatformPermissionCodes.UsersView).Key;
        var store = db.Permissions.Single(p => p.Code == "staff.view").Id;
        Assert.Equal(403, (await service.ReplaceRolePermissionsAsync(admin.Id, adminRole.Id, [view])).StatusCode);
        Assert.Equal(200, (await service.ReplaceRolePermissionsAsync(super.Id, adminRole.Id, [view])).StatusCode);
        Assert.Equal(400, (await service.ReplaceRolePermissionsAsync(super.Id, adminRole.Id, [view, store])).StatusCode);
        Assert.Equal(400, (await service.ReplaceRolePermissionsAsync(super.Id, adminRole.Id, [view, view])).StatusCode);
        var detail = (RolePermissionsDto)(await service.GetRolePermissionsAsync(super.Id, adminRole.Id)).Data!;
        Assert.Equal(view, Assert.Single(detail.Permissions).Id);
        db.Set<IdentityUserRole<Guid>>().Add(new() { UserId = super.Id, RoleId = adminRole.Id });
        await db.SaveChangesAsync();
        Assert.Equal(403, (await service.ReplaceRolePermissionsAsync(super.Id, adminRole.Id, [])).StatusCode);
        super.IsActive = false; await db.SaveChangesAsync();
        Assert.Equal(403, (await service.GetRolesAsync(super.Id)).StatusCode);
    }

    [Fact]
    public async Task CachedResults_AreRevalidatedAcrossInstances()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var first = new AppDbContext(options);
        first.Database.EnsureCreated();
        var (user, role) = AddRole(first, PlatformRoles.PlatformAdmin);
        var id = PlatformPermissionCodes.ById.Single(p => p.Value == PlatformPermissionCodes.UsersView).Key;
        first.RolePermissions.Add(new() { RoleId = role.Id, PermissionId = id });
        await first.SaveChangesAsync();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new PlatformPermissionService(first, cache);
        Assert.True(await service.HasPermissionAsync(user.Id, PlatformPermissionCodes.UsersView));
        await using var otherNode = new AppDbContext(options);
        otherNode.RolePermissions.Remove(await otherNode.RolePermissions.SingleAsync());
        await otherNode.SaveChangesAsync();
        Assert.False(await service.HasPermissionAsync(user.Id, PlatformPermissionCodes.UsersView));
    }

    [Fact]
    public async Task Seeder_RetriesAfterAmbiguousSaveWithoutDuplicatingGrants()
    {
        var failure = new ThrowAfterSave();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ReplaceService<IExecutionStrategyFactory, RetryFactory>().AddInterceptors(failure).Options;
        using var db = new AppDbContext(options);
        db.Database.EnsureCreated();
        var (_, role) = AddRole(db, PlatformRoles.PlatformAdmin);
        failure.Armed = true;
        await new PlatformPermissionSeeder(db).SeedAsync();
        Assert.Equal(17, await db.RolePermissions.CountAsync(x => x.RoleId == role.Id));
        Assert.Single(db.PlatformPermissionSeeds);
    }

    [Fact]
    public async Task Replace_RetriesAfterAmbiguousSaveWithoutDuplicatingGrants()
    {
        var failure = new ThrowAfterSave();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ReplaceService<IExecutionStrategyFactory, RetryFactory>().AddInterceptors(failure).Options;
        using var db = new AppDbContext(options);
        db.Database.EnsureCreated();
        var (actor, _) = AddRole(db, PlatformRoles.SuperAdmin);
        var (_, role) = AddRole(db, PlatformRoles.PlatformSupport);
        var id = PlatformPermissionCodes.ById.Single(p => p.Value == PlatformPermissionCodes.UsersView).Key;
        failure.Armed = true;
        Assert.Equal(200, (await new PlatformPermissionService(db).ReplaceRolePermissionsAsync(actor.Id, role.Id, [id])).StatusCode);
        Assert.Single(db.RolePermissions);
        Assert.Single(db.PlatformPermissionSeeds);
    }

    [Fact]
    public async Task StoreScopedGrants_DoNotGrantTheSamePlatformCode()
    {
        using var db = CreateDb();
        var (user, _) = AddRole(db, PlatformRoles.PlatformAdmin);
        var id = PlatformPermissionCodes.ById.Single(p => p.Value == PlatformPermissionCodes.ProductsView).Key;
        var store = new Store();
        var storeRole = new StoreRole { StoreId = store.Id, Name = "Store admin" };
        var member = new StoreMember { StoreId = store.Id, UserId = user.Id };
        db.Stores.Add(store); db.StoreRoles.Add(storeRole); db.StoreMembers.Add(member);
        db.StoreMemberRoles.Add(new() { StoreId = store.Id, StoreRoleId = storeRole.Id, StoreMemberId = member.Id });
        db.StoreRolePermissions.Add(new() { StoreRoleId = storeRole.Id, PermissionId = id });
        await db.SaveChangesAsync();
        Assert.False(await new PlatformPermissionService(db).HasPermissionAsync(user.Id, PlatformPermissionCodes.ProductsView));
    }

    private sealed class ThrowAfterSave : SaveChangesInterceptor
    {
        public bool Armed { get; set; }
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (Armed) { Armed = false; throw new RetryException(); }
            return ValueTask.FromResult(result);
        }
    }
    private sealed class RetryException : Exception;
    private sealed class RetryFactory(ExecutionStrategyDependencies dependencies) : IExecutionStrategyFactory
    {
        public IExecutionStrategy Create() => new RetryStrategy(dependencies);
    }
    private sealed class RetryStrategy(ExecutionStrategyDependencies dependencies) : ExecutionStrategy(dependencies, 1, TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception) => exception is RetryException;
    }

    [Fact]
    public void PermissionQuery_TranslatesToSqlServerWithoutConnecting()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=DesignOnly;Trusted_Connection=True;TrustServerCertificate=True").Options);
        var method = typeof(PlatformPermissionService).GetMethod("EffectivePermissions", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var query = (IQueryable<Permission>)method.Invoke(new PlatformPermissionService(db), [Guid.NewGuid()])!;
        var sql = query.Distinct().ToQueryString();
        Assert.Contains("[core].[tbl_Users]", sql);
        Assert.Contains("[core].[tbl_UserRoles]", sql);
        Assert.Contains("[core].[tbl_RolePermissions]", sql);
        Assert.Contains("[IsActive]", sql);
    }

    [Fact]
    public void Migration_IsAdditive_AndModelIsCurrent()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=DesignOnly;Trusted_Connection=True;TrustServerCertificate=True", sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "core")).Options);
        Assert.False(db.Database.HasPendingModelChanges());
        var script = db.GetService<IMigrator>().GenerateScript("20261219064122_StoreMembershipFoundation", "20261219073044_PlatformPermissionCacheRevision");
        Assert.Contains("CREATE TABLE [core].[tbl_RolePermissions]", script);
        Assert.Contains("CREATE TABLE [core].[tbl_PlatformPermissionSeeds]", script);
        Assert.Contains("CREATE TABLE [core].[tbl_PlatformPermissionRevision]", script);
        Assert.Contains("TR_tbl_RolePermissions_Revision", script);
        Assert.Contains("TR_tbl_Permissions_Revision", script);
        Assert.DoesNotContain("DROP TABLE", script);
        Assert.DoesNotContain("DELETE FROM", script);
        Assert.DoesNotContain("UPDATE [core].[tbl_Permissions]", script);
    }
}
