using System.Security.Claims;
using Market.API.Application.Common.Authorization;
using Market.API.Application.Common.Interfaces;
using Market.API.Controllers;
using Market.API.Persistence;
using Market.API.Persistence.Identity;
using Market.Shared.Contracts.User;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Market.API.Tests;

public class TokenRevocationAndOwnershipTests
{
    private static readonly UserProfileResponse Profile =
        new(Guid.NewGuid(), "Name", "a@b.com", null, null, DateTime.UtcNow, null);

    [Fact]
    public async Task GetProfile_OtherUsersProfile_IsForbidden()
    {
        var identity = new Mock<IIdentityService>();
        var controller = CreateController(identity.Object, Guid.NewGuid(), PlatformRoles.Customer);

        var result = await controller.GetProfile(Guid.NewGuid());

        Assert.IsType<ForbidResult>(result);
        identity.Verify(x => x.GetUserProfileAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task GetProfile_OwnProfile_ReturnsOk()
    {
        var userId = Guid.NewGuid();
        var identity = new Mock<IIdentityService>();
        identity.Setup(x => x.GetUserProfileAsync(userId)).ReturnsAsync((true, Profile, null));
        var controller = CreateController(identity.Object, userId, PlatformRoles.Customer);

        var result = await controller.GetProfile(userId);

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task GetProfile_PlatformAdmin_CanReadOtherProfile()
    {
        var targetId = Guid.NewGuid();
        var identity = new Mock<IIdentityService>();
        identity.Setup(x => x.GetUserProfileAsync(targetId)).ReturnsAsync((true, Profile, null));
        var controller = CreateController(identity.Object, Guid.NewGuid(), PlatformRoles.PlatformAdmin, canView: true);

        var result = await controller.GetProfile(targetId);

        Assert.IsType<OkObjectResult>(result);
    }

    [Theory]
    [InlineData(PlatformRoles.PlatformAdmin)]
    [InlineData(PlatformRoles.SuperAdmin)]
    public async Task GetProfile_StaleAdminClaimWithoutPermission_IsForbidden(string role)
    {
        var identity = new Mock<IIdentityService>();
        var controller = CreateController(identity.Object, Guid.NewGuid(), role);
        Assert.IsType<ForbidResult>(await controller.GetProfile(Guid.NewGuid()));
        identity.Verify(x => x.GetUserProfileAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task GetProfile_SupportWithPermission_CanReadOtherProfile()
    {
        var target = Guid.NewGuid();
        var identity = new Mock<IIdentityService>();
        identity.Setup(x => x.GetUserProfileAsync(target)).ReturnsAsync((true, Profile, null));
        var controller = CreateController(identity.Object, Guid.NewGuid(), PlatformRoles.PlatformSupport, canView: true);
        Assert.IsType<OkObjectResult>(await controller.GetProfile(target));
    }

    [Fact]
    public async Task UpdateProfile_OtherUsersProfile_IsForbidden_EvenForAdmin()
    {
        var identity = new Mock<IIdentityService>();
        var controller = CreateController(identity.Object, Guid.NewGuid(), PlatformRoles.SuperAdmin);

        var result = await controller.UpdateProfile(
            Guid.NewGuid(),
            new UpdateUserProfileRequest("Name", "a@b.com", null, null));

        Assert.IsType<ForbidResult>(result);
        identity.Verify(x => x.UpdateUserProfileAsync(It.IsAny<Guid>(), It.IsAny<UpdateUserProfileRequest>()), Times.Never);
    }

    [Fact]
    public async Task Logout_RevokesAccessAndRefreshTokens()
    {
        var (service, db) = await CreateServiceWithUserAsync();
        var login = (await service.LoginAsync("user@market.com", "ValidPass123!")).Item2!;

        await service.LogoutAsync(login.Token, login.RefreshToken);

        Assert.Equal(2, await db.RevokedTokens.CountAsync());
        var (refreshed, _) = await service.RefreshTokenAsync(login.RefreshToken);
        Assert.False(refreshed);
    }

    [Fact]
    public async Task IsTokenRevoked_AfterLogout_ReturnsTrueForAccessTokenJti()
    {
        var (service, _) = await CreateServiceWithUserAsync();
        var login = (await service.LoginAsync("user@market.com", "ValidPass123!")).Item2!;
        var jti = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(login.Token).Id;

        Assert.False(await service.IsTokenRevokedAsync(jti));
        await service.LogoutAsync(login.Token, null);

        Assert.True(await service.IsTokenRevokedAsync(jti));
    }

    [Fact]
    public async Task Logout_InvalidTokens_AreIgnored()
    {
        var (service, db) = await CreateServiceWithUserAsync();

        await service.LogoutAsync("garbage", "also-garbage");

        Assert.Empty(db.RevokedTokens);
    }

    private static async Task<(IdentityService Service, AppDbContext Db)> CreateServiceWithUserAsync()
    {
        var user = new ApplicationUser { Email = "user@market.com", UserName = "user", FullName = "User", IsActive = true };
        var userManager = new Mock<UserManager<ApplicationUser>>(
            new Mock<IUserStore<ApplicationUser>>().Object, null!, null!, null!, null!, null!, null!, null!, null!);
        userManager.Setup(x => x.FindByEmailAsync("user@market.com")).ReturnsAsync(user);
        userManager.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        userManager.Setup(x => x.CheckPasswordAsync(user, "ValidPass123!")).ReturnsAsync(true);
        userManager.Setup(x => x.GetRolesAsync(user)).ReturnsAsync(new List<string> { PlatformRoles.Customer });

        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "very-long-test-key-for-hmac-256-signing-1234567890",
                ["Jwt:Issuer"] = "market-tests",
                ["Jwt:Audience"] = "market-api"
            })
            .Build();

        await Task.CompletedTask;
        return (new IdentityService(userManager.Object, db, config, NullLogger<IdentityService>.Instance), db);
    }

    private static UserController CreateController(IIdentityService identityService, Guid callerId, string role, bool canView = false)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            new[]
            {
                new Claim(ClaimTypes.NameIdentifier, callerId.ToString()),
                new Claim(ClaimTypes.Role, role)
            },
            "test"));

        var permissions = new Mock<IPermissionService>();
        permissions.Setup(p => p.HasPermissionAsync(callerId, "users.view", It.IsAny<CancellationToken>()))
            .ReturnsAsync(canView);
        return new UserController(identityService, NullLogger<UserController>.Instance, permissions.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = principal }
            }
        };
    }
}
