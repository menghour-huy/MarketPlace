using System.IdentityModel.Tokens.Jwt;
using Market.API.Application.Common.Authorization;
using Market.API.Application.Common.Interfaces;
using Market.API.Persistence;
using Market.API.Persistence.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Market.API.Tests;

public class IdentityPhase1Tests
{
    [Fact]
    public async Task Registration_Succeeds_AssignsCustomer_AndNotStoreOwner()
    {
        var userManagerMock = CreateUserManagerMock();
        var db = CreateDbContext();
        var config = CreateJwtConfiguration();

        userManagerMock.Setup(x => x.FindByEmailAsync("new@market.com"))
            .ReturnsAsync((ApplicationUser?)null);
        userManagerMock.Setup(x => x.FindByNameAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);
        userManagerMock.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), "ValidPass123!"))
            .ReturnsAsync(IdentityResult.Success);
        userManagerMock.Setup(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), PlatformRoles.Customer))
            .ReturnsAsync(IdentityResult.Success);

        var service = new IdentityService(userManagerMock.Object, db, config, NullLogger<IdentityService>.Instance);

        var (succeeded, userId, errors) = await service.CreateUserAsync("New User", "newuser", "new@market.com", "ValidPass123!");

        Assert.True(succeeded);
        Assert.True(Guid.TryParse(userId, out _));
        Assert.Empty(errors);
        userManagerMock.Verify(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), PlatformRoles.Customer), Times.Once);
        userManagerMock.Verify(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), "StoreOwner"), Times.Never);
    }

    [Fact]
    public async Task Registration_DuplicateEmail_IsRejected()
    {
        var userManagerMock = CreateUserManagerMock();
        var db = CreateDbContext();
        var config = CreateJwtConfiguration();

        userManagerMock.Setup(x => x.FindByEmailAsync("dup@market.com"))
            .ReturnsAsync(new ApplicationUser { Email = "dup@market.com", FullName = "Existing" });

        var service = new IdentityService(userManagerMock.Object, db, config, NullLogger<IdentityService>.Instance);

        var (succeeded, userId, errors) = await service.CreateUserAsync("User", "user", "dup@market.com", "ValidPass123!");

        Assert.False(succeeded);
        Assert.Null(userId);
        Assert.Contains("A user with this email already exists.", errors);
        userManagerMock.Verify(x => x.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Registration_InvalidPassword_IsRejected()
    {
        var userManagerMock = CreateUserManagerMock();
        var db = CreateDbContext();
        var config = CreateJwtConfiguration();

        userManagerMock.Setup(x => x.FindByEmailAsync("new@market.com"))
            .ReturnsAsync((ApplicationUser?)null);
        userManagerMock.Setup(x => x.FindByNameAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);
        userManagerMock.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), "weak"))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Password too weak" }));

        var service = new IdentityService(userManagerMock.Object, db, config, NullLogger<IdentityService>.Instance);

        var (succeeded, userId, errors) = await service.CreateUserAsync("User", "user", "new@market.com", "weak");

        Assert.False(succeeded);
        Assert.Null(userId);
        Assert.Contains("Password too weak", errors);
    }

    [Fact]
    public async Task Registration_RoleAssignmentFailure_DeletesCreatedUser()
    {
        var userManagerMock = CreateUserManagerMock();
        var db = CreateDbContext();
        var config = CreateJwtConfiguration();

        ApplicationUser? createdUser = null;

        userManagerMock.Setup(x => x.FindByEmailAsync("new@market.com"))
            .ReturnsAsync((ApplicationUser?)null);
        userManagerMock.Setup(x => x.FindByNameAsync(It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser?)null);
        userManagerMock.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), "ValidPass123!"))
            .Callback<ApplicationUser, string>((u, _) => createdUser = u)
            .ReturnsAsync(IdentityResult.Success);
        userManagerMock.Setup(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), PlatformRoles.Customer))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Role assignment failed" }));
        userManagerMock.Setup(x => x.DeleteAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Success);

        var service = new IdentityService(userManagerMock.Object, db, config, NullLogger<IdentityService>.Instance);

        var (succeeded, _, errors) = await service.CreateUserAsync("User", "user", "new@market.com", "ValidPass123!");

        Assert.False(succeeded);
        Assert.Contains("Role assignment failed", errors);
        userManagerMock.Verify(x => x.DeleteAsync(createdUser!), Times.Once);
    }

    [Fact]
    public async Task Login_ValidCredentials_Succeeds_AndReturnsPlatformRoles()
    {
        var userManagerMock = CreateUserManagerMock();
        var db = CreateDbContext();
        var config = CreateJwtConfiguration();

        var user = new ApplicationUser
        {
            Email = "user@market.com",
            UserName = "user",
            FullName = "Valid User",
            IsActive = true
        };

        userManagerMock.Setup(x => x.FindByEmailAsync("user@market.com")).ReturnsAsync(user);
        userManagerMock.Setup(x => x.CheckPasswordAsync(user, "ValidPass123!")).ReturnsAsync(true);
        userManagerMock.Setup(x => x.GetRolesAsync(user)).ReturnsAsync(new List<string> { PlatformRoles.Customer });

        var service = new IdentityService(userManagerMock.Object, db, config, NullLogger<IdentityService>.Instance);

        var (succeeded, result) = await service.LoginAsync("user@market.com", "ValidPass123!");

        Assert.True(succeeded);
        Assert.NotNull(result);
        Assert.Equal(user.Id, result!.UserId);
        Assert.Contains(PlatformRoles.Customer, result.Roles);
    }

    [Fact]
    public async Task Login_InvalidCredentials_Fails()
    {
        var userManagerMock = CreateUserManagerMock();
        var db = CreateDbContext();
        var config = CreateJwtConfiguration();

        var user = new ApplicationUser
        {
            Email = "user@market.com",
            UserName = "user",
            FullName = "User",
            IsActive = true
        };

        userManagerMock.Setup(x => x.FindByEmailAsync("user@market.com")).ReturnsAsync(user);
        userManagerMock.Setup(x => x.CheckPasswordAsync(user, "WrongPass")).ReturnsAsync(false);

        var service = new IdentityService(userManagerMock.Object, db, config, NullLogger<IdentityService>.Instance);

        var (succeeded, result) = await service.LoginAsync("user@market.com", "WrongPass");

        Assert.False(succeeded);
        Assert.Null(result);
    }

    [Fact]
    public async Task Login_InactiveUser_Fails()
    {
        var userManagerMock = CreateUserManagerMock();
        var db = CreateDbContext();
        var config = CreateJwtConfiguration();

        var user = new ApplicationUser
        {
            Email = "user@market.com",
            UserName = "user",
            FullName = "User",
            IsActive = false
        };

        userManagerMock.Setup(x => x.FindByEmailAsync("user@market.com")).ReturnsAsync(user);

        var service = new IdentityService(userManagerMock.Object, db, config, NullLogger<IdentityService>.Instance);

        var (succeeded, result) = await service.LoginAsync("user@market.com", "ValidPass123!");

        Assert.False(succeeded);
        Assert.Null(result);
        userManagerMock.Verify(x => x.CheckPasswordAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task AccessToken_ContainsUserAndPlatformRoles_AndNoStoreId()
    {
        var userManagerMock = CreateUserManagerMock();
        var db = CreateDbContext();
        var config = CreateJwtConfiguration();

        var user = new ApplicationUser
        {
            Email = "user@market.com",
            UserName = "user",
            FullName = "Token User",
            IsActive = true
        };

        userManagerMock.Setup(x => x.FindByEmailAsync("user@market.com")).ReturnsAsync(user);
        userManagerMock.Setup(x => x.CheckPasswordAsync(user, "ValidPass123!")).ReturnsAsync(true);
        userManagerMock.Setup(x => x.GetRolesAsync(user)).ReturnsAsync(new List<string> { PlatformRoles.Customer, PlatformRoles.PlatformSupport });

        var service = new IdentityService(userManagerMock.Object, db, config, NullLogger<IdentityService>.Instance);

        var (succeeded, result) = await service.LoginAsync("user@market.com", "ValidPass123!");

        Assert.True(succeeded);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result!.Token);

        Assert.Equal(user.Id.ToString(), jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal("market-tests", jwt.Issuer);
        Assert.Contains("market-api", jwt.Audiences);
        Assert.Contains(jwt.Claims, c =>
            (c.Type == "role" || c.Type == "http://schemas.microsoft.com/ws/2008/06/identity/claims/role")
            && c.Value == PlatformRoles.Customer);
        Assert.Contains(jwt.Claims, c =>
            (c.Type == "role" || c.Type == "http://schemas.microsoft.com/ws/2008/06/identity/claims/role")
            && c.Value == PlatformRoles.PlatformSupport);
        Assert.DoesNotContain(jwt.Claims, c => c.Type.Equals("storeId", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(jwt.Claims, c => c.Type.Contains("permission", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RefreshToken_HasNoStoreAuthorizationData_AndRefreshWorks()
    {
        var userManagerMock = CreateUserManagerMock();
        var db = CreateDbContext();
        var config = CreateJwtConfiguration();

        var user = new ApplicationUser
        {
            Email = "refresh@market.com",
            UserName = "refresh",
            FullName = "Refresh User",
            IsActive = true
        };

        userManagerMock.Setup(x => x.FindByEmailAsync("refresh@market.com")).ReturnsAsync(user);
        userManagerMock.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        userManagerMock.Setup(x => x.CheckPasswordAsync(user, "ValidPass123!")).ReturnsAsync(true);
        userManagerMock.Setup(x => x.GetRolesAsync(user)).ReturnsAsync(new List<string> { PlatformRoles.Customer });

        var service = new IdentityService(userManagerMock.Object, db, config, NullLogger<IdentityService>.Instance);

        var (loginSucceeded, loginResult) = await service.LoginAsync("refresh@market.com", "ValidPass123!");
        Assert.True(loginSucceeded);

        var refreshJwt = new JwtSecurityTokenHandler().ReadJwtToken(loginResult!.RefreshToken);
        Assert.Equal("market-tests", refreshJwt.Issuer);
        Assert.Contains("market-api", refreshJwt.Audiences);
        Assert.Contains(refreshJwt.Claims, c => c.Type == "token_type" && c.Value == "refresh");
        Assert.DoesNotContain(refreshJwt.Claims, c => c.Type == "role");
        Assert.DoesNotContain(refreshJwt.Claims, c => c.Type.Equals("storeId", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refreshJwt.Claims, c => c.Type.Contains("permission", StringComparison.OrdinalIgnoreCase));

        var (refreshSucceeded, refreshResult) = await service.RefreshTokenAsync(loginResult.RefreshToken);
        Assert.True(refreshSucceeded);
        Assert.NotNull(refreshResult);

        var refreshedAccessJwt = new JwtSecurityTokenHandler().ReadJwtToken(refreshResult!.Token);
        Assert.DoesNotContain(refreshedAccessJwt.Claims, c => c.Type.Equals("storeId", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AppDbContext_UsesApplicationRoleAndGuidKey_AndIdentityMappings()
    {
        var baseType = typeof(AppDbContext).BaseType!;
        Assert.True(baseType.IsGenericType);

        var args = baseType.GetGenericArguments();
        Assert.Equal(typeof(ApplicationUser), args[0]);
        Assert.Equal(typeof(ApplicationRole), args[1]);
        Assert.Equal(typeof(Guid), args[2]);

        using var db = CreateDbContext();
        var model = db.Model;

        var userEntity = model.FindEntityType(typeof(ApplicationUser));
        Assert.NotNull(userEntity);
        Assert.Equal("tbl_Users", userEntity!.GetTableName());
        Assert.Equal("core", userEntity.GetSchema());

        var roleEntity = model.FindEntityType(typeof(ApplicationRole));
        Assert.NotNull(roleEntity);
        Assert.Equal("tbl_Roles", roleEntity!.GetTableName());
        Assert.Equal("core", roleEntity.GetSchema());

        var userRoleEntity = model.FindEntityType(typeof(IdentityUserRole<Guid>));
        Assert.NotNull(userRoleEntity);
        Assert.Equal("tbl_UserRoles", userRoleEntity!.GetTableName());
        Assert.Equal("core", userRoleEntity.GetSchema());
    }

    private static Mock<UserManager<ApplicationUser>> CreateUserManagerMock()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        return new Mock<UserManager<ApplicationUser>>(
            store.Object,
            null!,
            null!,
            null!,
            null!,
            null!,
            null!,
            null!,
            null!);
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new AppDbContext(options);
    }

    private static IConfiguration CreateJwtConfiguration() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "very-long-test-key-for-hmac-256-signing-1234567890",
                ["Jwt:Issuer"] = "market-tests",
                ["Jwt:Audience"] = "market-api",
                ["Jwt:ExpiryMinutes"] = "60",
                ["Jwt:RefreshExpiryDays"] = "7"
            })
            .Build();
}
