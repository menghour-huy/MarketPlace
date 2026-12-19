using System.Security.Claims;
using FluentValidation;
using FluentValidation.Results;
using Market.API.Application;
using Market.API.Application.Admin.Users;
using Market.API.Application.Common.Authorization;
using Market.API.Application.Common.Interfaces;
using Market.API.Application.PlatformPermissions;
using Market.API.Persistence;
using Market.API.Persistence.Identity;
using Market.API.Persistence.Permissions;
using Market.Shared.Contracts.Admin;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Market.API.Tests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MARKET_ADMIN_TEST_SQLSERVER")))
            Skip = "Set MARKET_ADMIN_TEST_SQLSERVER to a SQL Server connection string to run isolated database tests.";
    }
}

public class AdminUserIntegrationTests
{
    [SqlServerFact]
    public async Task ListFiltersSortsAndPaginates_AndEnforcesSecurityMutations()
    {
        await using var test = await TestDatabase.CreateAsync();
        var super = await test.AddUser("Super", PlatformRoles.SuperAdmin);
        var admin = await test.AddUser("Admin", PlatformRoles.PlatformAdmin);
        var supportA = await test.AddUser("Alpha Support", PlatformRoles.PlatformSupport, createdAt: new DateTime(2020, 1, 1));
        var supportB = await test.AddUser("Beta Support", PlatformRoles.PlatformSupport, createdAt: new DateTime(2021, 1, 1));
        var inactive = await test.AddUser("Inactive Support", PlatformRoles.PlatformSupport, active: false);
        var customer = await test.AddUser("Customer", PlatformRoles.Customer);

        var list = await test.Call(super, s => s.ListAsync(new(super, 1, 1, "support", "PlatformSupport", "Active", "Name", false), default));
        var page = Assert.IsType<AdminUserPage>(list.Data);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(1, page.Page);
        Assert.Equal(1, page.PageSize);
        var listItem = Assert.Single(page.Items);
        Assert.Equal(supportA, listItem.Id);
        Assert.Equal(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), listItem.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, listItem.CreatedAt.Kind);
        Assert.Null(listItem.UpdatedAt);
        var second = await test.Call(super, s => s.ListAsync(new(super, 2, 1, null, "PlatformSupport", "Active", "CreatedAt", true), default));
        Assert.Equal(supportA, Assert.Single(Assert.IsType<AdminUserPage>(second.Data).Items).Id);
        var inactiveList = await test.Call(admin, s => s.ListAsync(new(admin, 1, 20, null, "PlatformSupport", "Inactive", null, false), default));
        Assert.Equal(inactive, Assert.Single(Assert.IsType<AdminUserPage>(inactiveList.Data).Items).Id);
        Assert.Equal(400, (await test.Call(super, s => s.ListAsync(new(super, 0, 20, null, null, null, null, false), default))).StatusCode);
        Assert.Equal(400, (await test.Call(super, s => s.ListAsync(new(super, 1, 20, null, "Owner", null, null, false), default))).StatusCode);
        Assert.Equal(403, (await test.Call(customer, s => s.GetAsync(new(customer, super), default))).StatusCode);
        Assert.Equal(403, (await test.Call(inactive, s => s.GetAsync(new(inactive, super), default))).StatusCode);
        Assert.Equal(403, (await test.Call(customer, s => s.GetAsync(new(super, super), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.UpdateProfileAsync(new(admin, super, new("Name", "name@example.test", "name")), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.UpdateStatusAsync(new(admin, super, new(false)), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.ChangeRoleAsync(new(admin, super, PlatformRoles.Customer, true), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.UpdateProfileAsync(new(admin, supportA, new("Name", "name@example.test", "name")), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.UpdateStatusAsync(new(admin, supportA, new(false)), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.ChangeRoleAsync(new(admin, supportA, PlatformRoles.Customer, true), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.ChangeRoleAsync(new(admin, customer, PlatformRoles.PlatformSupport, true), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.ChangeRoleAsync(new(admin, customer, PlatformRoles.SuperAdmin, true), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.ChangeRoleAsync(new(admin, admin, PlatformRoles.PlatformAdmin, false), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.ChangeRoleAsync(new(admin, admin, PlatformRoles.SuperAdmin, true), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.ChangeRoleAsync(new(admin, admin, PlatformRoles.PlatformSupport, true), default))).StatusCode);
        Assert.Equal(200, (await test.Call(super, s => s.ChangeRoleAsync(new(super, admin, PlatformRoles.PlatformSupport, true), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.ChangeRoleAsync(new(admin, admin, PlatformRoles.PlatformSupport, false), default))).StatusCode);
        var adminDetails = await test.Call(super, s => s.GetAsync(new(super, admin), default));
        Assert.Contains(PlatformRoles.PlatformSupport, Assert.IsType<AdminUserDto>(adminDetails.Data).Roles);
        Assert.Equal(403, (await test.Call(super, s => s.ChangeRoleAsync(new(super, super, PlatformRoles.SuperAdmin, false), default))).StatusCode);
        Assert.Equal(409, (await test.Call(super, s => s.UpdateStatusAsync(new(super, super, new(false)), default))).StatusCode);
        Assert.Equal(400, (await test.Call(super, s => s.UpdateStatusAsync(new(super, customer, new(null)), default))).StatusCode);
        Assert.Equal(200, (await test.Call(admin, s => s.UpdateStatusAsync(new(admin, customer, new(false)), default))).StatusCode);
        Assert.Equal(403, (await test.Call(customer, s => s.GetAsync(new(customer, customer), default))).StatusCode);
        Assert.Equal(200, (await test.Call(super, s => s.ChangeRoleAsync(new(super, customer, PlatformRoles.PlatformSupport, true), default))).StatusCode);
        Assert.Equal(200, (await test.Call(super, s => s.ChangeRoleAsync(new(super, customer, PlatformRoles.PlatformSupport, false), default))).StatusCode);
        Assert.Equal(200, (await test.Call(super, s => s.UpdateStatusAsync(new(super, customer, new(true)), default))).StatusCode);
        Assert.Equal(200, (await test.Call(super, s => s.ChangeRoleAsync(new(super, customer, PlatformRoles.PlatformAdmin, true), default))).StatusCode);
        Assert.Equal(200, (await test.Call(customer, s => s.GetAsync(new(customer, customer), default))).StatusCode);
        Assert.Equal(200, (await test.Call(super, s => s.ChangeRoleAsync(new(super, customer, PlatformRoles.PlatformAdmin, false), default))).StatusCode);
        Assert.Equal(403, (await test.Call(customer, s => s.GetAsync(new(customer, customer), default))).StatusCode);
        var profile = await test.Call(super, s => s.UpdateProfileAsync(new(super, customer, new("Customer Updated", "updated@example.test", "updated")), default));
        Assert.Equal("Customer Updated", Assert.IsType<AdminUserDto>(profile.Data).FullName);
        var detail = Assert.IsType<AdminUserDto>((await test.Call(super, s => s.GetAsync(new(super, customer), default))).Data);
        Assert.Equal(DateTimeKind.Utc, detail.CreatedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, detail.UpdatedAt!.Value.Kind);
        var duplicate = await test.Call(super, s => s.UpdateProfileAsync(new(super, supportA, new("Another", "updated@example.test", "another")), default));
        Assert.Equal(409, duplicate.StatusCode);
        Assert.NotEmpty(duplicate.Errors!);
        Assert.Equal(404, (await test.Call(super, s => s.GetAsync(new(super, Guid.NewGuid()), default))).StatusCode);
        Assert.NotEqual(supportA, supportB);

        Assert.Equal(200, (await test.Call(super, s => s.UpdateStatusAsync(new(super, admin, new(false)), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.CheckAccessAsync(new(admin), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.GetAsync(new(admin, customer), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.ListAsync(new(admin, 1, 20, null, null, null, null, false), default))).StatusCode);
        Assert.Equal(200, (await test.Call(super, s => s.UpdateStatusAsync(new(super, admin, new(true)), default))).StatusCode);
        Assert.Equal(200, (await test.Call(super, s => s.ChangeRoleAsync(new(super, admin, PlatformRoles.PlatformAdmin, false), default))).StatusCode);
        Assert.Equal(200, (await test.Call(admin, s => s.CheckAccessAsync(new(admin), default))).StatusCode);
        Assert.Equal(200, (await test.Call(admin, s => s.GetAsync(new(admin, customer), default))).StatusCode);
        Assert.Equal(200, (await test.Call(admin, s => s.ListAsync(new(admin, 1, 20, null, null, null, null, false), default))).StatusCode);
        Assert.Equal(403, (await test.Call(admin, s => s.UpdateStatusAsync(new(admin, customer, new(false)), default))).StatusCode);
    }

    [SqlServerFact]
    public async Task ProfileChanges_ResetConfirmationOnlyWhenEmailChanges()
    {
        await using var test = await TestDatabase.CreateAsync();
        var actor = await test.AddUser("Admin", PlatformRoles.PlatformAdmin);
        var target = await test.AddUser("Customer", PlatformRoles.Customer);
        await using var scope = test.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == target);
        user.EmailConfirmed = true;
        var originalEmail = user.Email!;
        var originalStamp = user.SecurityStamp;
        await db.SaveChangesAsync();

        var unchanged = await test.Call(actor, s => s.UpdateProfileAsync(new(actor, target, new("New Name", originalEmail, "changedname")), default));
        Assert.Equal(200, unchanged.StatusCode);
        var stored = await db.Users.AsNoTracking().SingleAsync(u => u.Id == target);
        Assert.True(stored.EmailConfirmed);
        Assert.Equal(originalStamp, stored.SecurityStamp);

        var invalid = await test.Call(actor, s => s.UpdateProfileAsync(new(actor, target, new("Invalid Name", "new@example.test", "invalid user")), default));
        Assert.Equal(400, invalid.StatusCode);
        Assert.NotEmpty(invalid.Errors!);
        stored = await db.Users.AsNoTracking().SingleAsync(u => u.Id == target);
        Assert.Equal(originalEmail, stored.Email);
        Assert.True(stored.EmailConfirmed);
        Assert.Equal(originalStamp, stored.SecurityStamp);
        Assert.Equal("New Name", stored.FullName);

        var changed = await test.Call(actor, s => s.UpdateProfileAsync(new(actor, target, new("New Name", "new@example.test", "changedname")), default));
        Assert.Equal(200, changed.StatusCode);
        stored = await db.Users.AsNoTracking().SingleAsync(u => u.Id == target);
        Assert.Equal("new@example.test", stored.Email);
        Assert.False(stored.EmailConfirmed);
        Assert.NotEqual(originalStamp, stored.SecurityStamp);
    }

    [SqlServerFact]
    public async Task ReadsCompleteWhileMutationAppLockIsHeld()
    {
        await using var test = await TestDatabase.CreateAsync();
        var actor = await test.AddUser("Admin", PlatformRoles.PlatformAdmin);
        await using var scope = test.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource = N'Market.AdminUsers', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 5000; IF @result < 0 THROW 51000, 'Could not acquire test lock.', 1;";
        await command.ExecuteNonQueryAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            var reads = await Task.WhenAll(
                test.Call(actor, s => s.CheckAccessAsync(new(actor), timeout.Token)),
                test.Call(actor, s => s.GetAsync(new(actor, actor), timeout.Token)),
                test.Call(actor, s => s.ListAsync(new(actor, 1, 20, null, null, null, null, false), timeout.Token)))
                .WaitAsync(timeout.Token);
            Assert.All(reads, r => Assert.Equal(200, r.StatusCode));
        }
        finally
        {
            timeout.Cancel();
            await transaction.RollbackAsync();
        }
    }

    [SqlServerFact]
    public async Task ListReadDoesNotBlockUserOrRoleWrites()
    {
        var gate = new BlockingListValidator();
        await using var test = await TestDatabase.CreateAsync(services => services.AddSingleton<IValidator<ListAdminUsers>>(gate));
        var actor = await test.AddUser("Admin", PlatformRoles.PlatformAdmin);
        var target = await test.AddUser("Customer", PlatformRoles.Customer);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var read = test.Call(actor, s => s.ListAsync(new(actor, 1, 20, null, null, null, null, false), timeout.Token));
        try
        {
            await gate.Entered.Task.WaitAsync(timeout.Token);
            await using var scope = test.Services.CreateAsyncScope();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await manager.FindByIdAsync(target.ToString());
            Assert.NotNull(user);
            user.FullName = "Updated while reading";
            Assert.True((await manager.UpdateAsync(user).WaitAsync(timeout.Token)).Succeeded);
            Assert.True((await manager.AddToRoleAsync(user, PlatformRoles.PlatformSupport).WaitAsync(timeout.Token)).Succeeded);
        }
        finally
        {
            gate.Release.TrySetResult();
        }
        Assert.Equal(200, (await read.WaitAsync(timeout.Token)).StatusCode);
    }

    [SqlServerFact]
    public async Task ConcurrentSuperAdminDeactivations_CannotRemoveBothAdministrators()
    {
        await using var test = await TestDatabase.CreateAsync();
        var first = await test.AddUser("First", PlatformRoles.SuperAdmin);
        var second = await test.AddUser("Second", PlatformRoles.SuperAdmin);
        var operations = new[]
        {
            Task.Run(() => test.Call(first, s => s.UpdateStatusAsync(new(first, second, new(false)), default))),
            Task.Run(() => test.Call(second, s => s.UpdateStatusAsync(new(second, first, new(false)), default)))
        };
        var results = await Task.WhenAll(operations);
        Assert.Single(results, r => r.StatusCode == 200);
        Assert.Single(results, r => r.StatusCode == 403 || r.StatusCode == 409);
        await using var scope = test.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Users.CountAsync(u => u.IsActive && (u.Id == first || u.Id == second)));
        var active = await db.Users.Where(u => u.IsActive && (u.Id == first || u.Id == second)).Select(u => u.Id).SingleAsync();
        var inactive = active == first ? second : first;
        Assert.Equal(200, (await test.Call(active, s => s.UpdateStatusAsync(new(active, inactive, new(true)), default))).StatusCode);
        var removals = await Task.WhenAll(
            Task.Run(() => test.Call(first, s => s.ChangeRoleAsync(new(first, second, PlatformRoles.SuperAdmin, false), default))),
            Task.Run(() => test.Call(second, s => s.ChangeRoleAsync(new(second, first, PlatformRoles.SuperAdmin, false), default))));
        Assert.Single(removals, r => r.StatusCode == 200);
        Assert.Single(removals, r => r.StatusCode == 403 || r.StatusCode == 409);
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Single(await manager.GetUsersInRoleAsync(PlatformRoles.SuperAdmin));
    }
}

internal sealed class BlockingListValidator : AbstractValidator<ListAdminUsers>
{
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async Task<ValidationResult> ValidateAsync(ValidationContext<ListAdminUsers> context, CancellationToken cancellation = default)
    {
        Entered.TrySetResult();
        await Release.Task.WaitAsync(cancellation);
        return await base.ValidateAsync(context, cancellation);
    }
}

internal sealed class TestDatabase : IAsyncDisposable
{
    private readonly string masterConnection;
    private readonly string databaseName;
    public ServiceProvider Services { get; }

    private TestDatabase(string masterConnection, string databaseName, ServiceProvider services) =>
        (this.masterConnection, this.databaseName, Services) = (masterConnection, databaseName, services);

    public static async Task<TestDatabase> CreateAsync(Action<IServiceCollection>? configure = null, Func<IServiceProvider, Task>? beforePlatformUpgrade = null)
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("MARKET_ADMIN_TEST_SQLSERVER"))
        { InitialCatalog = "master", Pooling = false };
        var master = builder.ConnectionString;
        var name = "MarketAdminUserTests_" + Guid.NewGuid().ToString("N");
        await using (var connection = new SqlConnection(master))
        {
            await connection.OpenAsync();
            await using var command = new SqlCommand($"CREATE DATABASE [{name}]", connection);
            await command.ExecuteNonQueryAsync();
        }
        builder.InitialCatalog = name;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(builder.ConnectionString, sql => sql.EnableRetryOnFailure()));
        services.AddIdentityCore<ApplicationUser>(o => o.User.RequireUniqueEmail = true)
            .AddRoles<ApplicationRole>().AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<IPermissionService, PlatformPermissionService>();
        services.AddScoped<IPlatformPermissionManagementService, PlatformPermissionService>();
        services.AddScoped<IPlatformPermissionSeeder, PlatformPermissionSeeder>();
        configure?.Invoke(services);
        var provider = services.BuildServiceProvider();
        var test = new TestDatabase(master, name, provider);
        try
        {
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (beforePlatformUpgrade is not null)
            {
                await db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>().MigrateAsync("20261219064122_StoreMembershipFoundation");
                await beforePlatformUpgrade(scope.ServiceProvider);
            }
            await db.Database.MigrateAsync();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
            foreach (var role in PlatformRoles.All)
                if (!await roleManager.RoleExistsAsync(role))
                    Assert.True((await roleManager.CreateAsync(new ApplicationRole { Name = role })).Succeeded);
            await scope.ServiceProvider.GetRequiredService<IPlatformPermissionSeeder>().SeedAsync();
            return test;
        }
        catch
        {
            await test.DisposeAsync();
            throw;
        }
    }

    public async Task<Guid> AddUser(string name, string role, bool active = true, DateTime? createdAt = null)
    {
        await using var scope = Services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { FullName = name, UserName = Guid.NewGuid().ToString("N"), Email = Guid.NewGuid().ToString("N") + "@example.test", IsActive = active, CreatedAt = createdAt ?? DateTime.UtcNow };
        var result = await manager.CreateAsync(user);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
        result = await manager.AddToRoleAsync(user, role);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
        return user.Id;
    }

    public async Task<AdminResult> Call(Guid actor, Func<IAdminUserService, Task<AdminResult>> operation)
    {
        await using var scope = Services.CreateAsyncScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, actor.ToString()) }, "test")) };
        return await operation(scope.ServiceProvider.GetRequiredService<IAdminUserService>());
    }

    public async ValueTask DisposeAsync()
    {
        await Services.DisposeAsync();
        await using var connection = new SqlConnection(masterConnection);
        await connection.OpenAsync();
        await using var command = new SqlCommand($"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]", connection);
        await command.ExecuteNonQueryAsync();
    }
}
