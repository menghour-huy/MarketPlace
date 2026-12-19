using System.Data.Common;
using Market.API.Application.Common.Authorization;
using Market.API.Application.Common.Interfaces;
using Market.API.Application.PlatformPermissions;
using Market.API.Domain.Permissions;
using Market.API.Domain.Stores;
using Market.API.Persistence;
using Market.API.Persistence.Identity;
using Market.API.Persistence.Permissions;
using Market.Shared.Contracts.PlatformPermissions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace Market.API.Tests;

public class PlatformPermissionIntegrationTests
{
    [SqlServerFact]
    public async Task Upgrade_PreservesIdentityAndExistingStorePermissionAssignments()
    {
        Guid userId = default;
        Guid roleId = default;
        var originalPermissionId = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000001");
        await using var test = await TestDatabase.CreateAsync(beforePlatformUpgrade: async services =>
        {
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = services.GetRequiredService<RoleManager<ApplicationRole>>();
            Assert.True((await roles.CreateAsync(new ApplicationRole { Name = PlatformRoles.Customer })).Succeeded);
            var user = new ApplicationUser { FullName = "Existing User", UserName = "existing-user", Email = "existing@example.test", IsActive = true, CreatedAt = DateTime.UtcNow };
            Assert.True((await users.CreateAsync(user)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, PlatformRoles.Customer)).Succeeded);
            userId = user.Id;
            var db = services.GetRequiredService<AppDbContext>();
            var store = new Store();
            var role = new StoreRole { StoreId = store.Id, Name = "Existing store role" };
            roleId = role.Id;
            db.Stores.Add(store);
            db.StoreRoles.Add(role);
            db.StoreRolePermissions.Add(new StoreRolePermission { StoreRoleId = role.Id, PermissionId = originalPermissionId });
            await db.SaveChangesAsync();
        });
        await using var scope = test.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var preserved = await users.FindByIdAsync(userId.ToString());
        Assert.NotNull(preserved);
        Assert.Equal("Existing User", preserved.FullName);
        Assert.True(await users.IsInRoleAsync(preserved, PlatformRoles.Customer));
        Assert.True(await db.StoreRolePermissions.AnyAsync(p => p.StoreRoleId == roleId && p.PermissionId == originalPermissionId));
        Assert.Equal("products.view", (await db.Permissions.SingleAsync(p => p.Id == originalPermissionId)).Code);
    }

    [SqlServerFact]
    public async Task DefaultsAndReplacement_AreRestrictedLiveAndNotReseeded()
    {
        await using var test = await TestDatabase.CreateAsync();
        var super = await test.AddUser("Super", PlatformRoles.SuperAdmin);
        var admin = await test.AddUser("Admin", PlatformRoles.PlatformAdmin);
        var support = await test.AddUser("Support", PlatformRoles.PlatformSupport);
        var customer = await test.AddUser("Customer", PlatformRoles.Customer);
        var inactive = await test.AddUser("Inactive", PlatformRoles.PlatformAdmin, active: false);
        await using var first = test.Services.CreateAsyncScope();
        await using var second = test.Services.CreateAsyncScope();
        var db = first.ServiceProvider.GetRequiredService<AppDbContext>();
        var management = first.ServiceProvider.GetRequiredService<IPlatformPermissionManagementService>();
        var authorizer = second.ServiceProvider.GetRequiredService<IPermissionService>();
        var role = await db.Roles.SingleAsync(r => r.Name == PlatformRoles.PlatformAdmin);
        var view = await db.Permissions.SingleAsync(p => p.Code == "users.view");
        var update = await db.Permissions.SingleAsync(p => p.Code == "users.update");

        Assert.True(await authorizer.HasPermissionAsync(super, "roles.delete"));
        Assert.False(await authorizer.HasPermissionAsync(super, "staff.manage"));
        Assert.False(await authorizer.HasPermissionAsync(super, "not-a-real.permission"));
        Assert.True(await authorizer.HasPermissionAsync(admin, "users.view"));
        Assert.True(await authorizer.HasPermissionAsync(admin, "users.update"));
        Assert.True(await authorizer.HasPermissionAsync(support, "users.view"));
        Assert.False(await authorizer.HasPermissionAsync(support, "users.update"));
        Assert.False(await authorizer.HasPermissionAsync(customer, "users.view"));
        Assert.False(await authorizer.HasPermissionAsync(inactive, "users.view"));
        Assert.Equal(403, (await management.ReplaceRolePermissionsAsync(admin, role.Id, [view.Id])).StatusCode);
        Assert.Equal(400, (await management.ReplaceRolePermissionsAsync(super, role.Id, [Guid.NewGuid()])).StatusCode);
        Assert.Equal(400, (await management.ReplaceRolePermissionsAsync(super, role.Id, [view.Id, view.Id])).StatusCode);
        var superRole = await db.Roles.SingleAsync(r => r.Name == PlatformRoles.SuperAdmin);
        var customerRole = await db.Roles.SingleAsync(r => r.Name == PlatformRoles.Customer);
        Assert.NotEqual(200, (await management.ReplaceRolePermissionsAsync(super, superRole.Id, [view.Id])).StatusCode);
        Assert.NotEqual(200, (await management.ReplaceRolePermissionsAsync(super, customerRole.Id, [view.Id])).StatusCode);

        var replaced = await management.ReplaceRolePermissionsAsync(super, role.Id, [view.Id]);
        Assert.Equal(200, replaced.StatusCode);
        Assert.Equal("users.view", Assert.Single(Assert.IsType<RolePermissionsDto>(replaced.Data).Permissions).Code);
        Assert.True(await authorizer.HasPermissionAsync(admin, "users.view"));
        Assert.False(await authorizer.HasPermissionAsync(admin, "users.update"));
        await first.ServiceProvider.GetRequiredService<IPlatformPermissionSeeder>().SeedAsync();
        Assert.False(await authorizer.HasPermissionAsync(admin, "users.update"));
        Assert.DoesNotContain(await db.RolePermissions.AsNoTracking().ToListAsync(), x => x.RoleId == role.Id && x.PermissionId == update.Id);

        Assert.Equal(200, (await management.ReplaceRolePermissionsAsync(super, role.Id, [])).StatusCode);
        await first.ServiceProvider.GetRequiredService<IPlatformPermissionSeeder>().SeedAsync();
        Assert.False(await authorizer.HasPermissionAsync(admin, "users.view"));
    }

    [SqlServerFact]
    public async Task CacheHitsAvoidPermissionQueries_AndDatabaseChangesInvalidateOtherNodes()
    {
        await using var test = await TestDatabase.CreateAsync();
        var super = await test.AddUser("Super", PlatformRoles.SuperAdmin);
        var admin = await test.AddUser("Admin", PlatformRoles.PlatformAdmin);
        await using var scope = test.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var role = await db.Roles.SingleAsync(r => r.Name == PlatformRoles.PlatformAdmin);
        var permission = await db.Permissions.SingleAsync(p => p.Code == "users.view");
        var management = scope.ServiceProvider.GetRequiredService<IPlatformPermissionManagementService>();
        var queries = new PermissionQueryCounter();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(db.Database.GetConnectionString()).AddInterceptors(queries).Options;
        await using var firstDb = new AppDbContext(options);
        await using var secondDb = new AppDbContext(options);
        using var firstCache = new MemoryCache(new MemoryCacheOptions());
        using var secondCache = new MemoryCache(new MemoryCacheOptions());
        var first = new PlatformPermissionService(firstDb, firstCache);
        var second = new PlatformPermissionService(secondDb, secondCache);

        Assert.True(await first.HasPermissionAsync(admin, "users.view"));
        var afterFirst = queries.Count;
        Assert.True(afterFirst > 0);
        Assert.True(await first.HasPermissionAsync(admin, "users.view"));
        Assert.Equal(afterFirst, queries.Count);
        Assert.True(await second.HasPermissionAsync(admin, "users.view"));
        Assert.Equal(200, (await management.ReplaceRolePermissionsAsync(super, role.Id, [])).StatusCode);
        Assert.False(await first.HasPermissionAsync(admin, "users.view"));
        Assert.False(await second.HasPermissionAsync(admin, "users.view"));
        Assert.Equal(200, (await management.ReplaceRolePermissionsAsync(super, role.Id, [permission.Id])).StatusCode);
        Assert.True(await first.HasPermissionAsync(admin, "users.view"));
        Assert.True(await second.HasPermissionAsync(admin, "users.view"));

        permission.IsActive = false;
        await db.SaveChangesAsync();
        Assert.False(await first.HasPermissionAsync(admin, "users.view"));
        Assert.False(await second.HasPermissionAsync(admin, "users.view"));
        permission.IsActive = true;
        await db.SaveChangesAsync();
        Assert.True(await first.HasPermissionAsync(admin, "users.view"));
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByIdAsync(admin.ToString());
        Assert.NotNull(user);
        Assert.True((await users.RemoveFromRoleAsync(user, PlatformRoles.PlatformAdmin)).Succeeded);
        Assert.False(await first.HasPermissionAsync(admin, "users.view"));
    }

    private sealed class PermissionQueryCounter : DbCommandInterceptor
    {
        public int Count { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("FROM [core].[tbl_Permissions]", StringComparison.Ordinal)) Count++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    [SqlServerFact]
    public async Task SelfModificationAndDuplicateRolePermissions_AreRejected()
    {
        await using var test = await TestDatabase.CreateAsync();
        var super = await test.AddUser("Super", PlatformRoles.SuperAdmin);
        await using var scope = test.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByIdAsync(super.ToString());
        Assert.NotNull(user);
        Assert.True((await users.AddToRoleAsync(user, PlatformRoles.PlatformSupport)).Succeeded);
        var role = await db.Roles.SingleAsync(r => r.Name == PlatformRoles.PlatformSupport);
        var permission = await db.Permissions.SingleAsync(p => p.Code == "users.view");
        var management = scope.ServiceProvider.GetRequiredService<IPlatformPermissionManagementService>();
        Assert.Equal(403, (await management.ReplaceRolePermissionsAsync(super, role.Id, [])).StatusCode);

        db.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permission.Id });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
