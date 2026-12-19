using System.Security.Claims;
using Market.API.Application.Common.Authorization;
using Market.API.Persistence.Identity;
using Market.API.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Market.API.Tests;

public class ActiveUserClaimsValidatorTests
{
    [Fact]
    public async Task ValidateAsync_ReplacesStaleRolesWithCurrentRoles()
    {
        var user = new ApplicationUser { FullName = "Example", IsActive = true };
        var users = CreateManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.GetRolesAsync(user)).ReturnsAsync(new List<string> { PlatformRoles.Customer });
        var principal = Principal(user.Id, PlatformRoles.SuperAdmin);

        var valid = await new ActiveUserClaimsValidator(users.Object).ValidateAsync(principal);

        Assert.True(valid);
        Assert.False(principal.IsInRole(PlatformRoles.SuperAdmin));
        Assert.True(principal.IsInRole(PlatformRoles.Customer));
    }

    [Fact]
    public async Task ValidateAsync_AddsNewlyGrantedRolesToAnExistingAccessToken()
    {
        var user = new ApplicationUser { FullName = "Example", IsActive = true };
        var users = CreateManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.GetRolesAsync(user)).ReturnsAsync(new List<string> { PlatformRoles.PlatformAdmin });
        var principal = Principal(user.Id, PlatformRoles.Customer);

        Assert.True(await new ActiveUserClaimsValidator(users.Object).ValidateAsync(principal));
        Assert.True(principal.IsInRole(PlatformRoles.PlatformAdmin));
        Assert.False(principal.IsInRole(PlatformRoles.Customer));
    }

    [Fact]
    public async Task ValidateAsync_DoesNotAcceptStaleClaimsWhenRoleLookupFails()
    {
        var user = new ApplicationUser { FullName = "Example", IsActive = true };
        var users = CreateManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.GetRolesAsync(user)).ThrowsAsync(new InvalidOperationException("Identity store unavailable"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ActiveUserClaimsValidator(users.Object).ValidateAsync(Principal(user.Id, PlatformRoles.SuperAdmin)));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task ValidateAsync_RejectsInactiveAccountsAndRefreshTokens(bool active, bool refresh)
    {
        var user = new ApplicationUser { FullName = "Example", IsActive = active };
        var users = CreateManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        var principal = Principal(user.Id, PlatformRoles.SuperAdmin);
        if (refresh) ((ClaimsIdentity)principal.Identity!).AddClaim(new Claim("token_type", "refresh"));

        Assert.False(await new ActiveUserClaimsValidator(users.Object).ValidateAsync(principal));
        users.Verify(x => x.GetRolesAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    [Fact]
    public async Task ValidateAsync_RejectsMissingOrDeletedSubject()
    {
        var users = CreateManager();
        users.Setup(x => x.FindByIdAsync(It.IsAny<string>())).ReturnsAsync((ApplicationUser?)null);
        var validator = new ActiveUserClaimsValidator(users.Object);
        Assert.False(await validator.ValidateAsync(new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "invalid") }, "Bearer"))));
        Assert.False(await validator.ValidateAsync(Principal(Guid.NewGuid(), PlatformRoles.SuperAdmin)));
        Assert.False(await validator.ValidateAsync(null));
    }

    private static ClaimsPrincipal Principal(Guid id, string role) => new(new ClaimsIdentity(new[]
    {
        new Claim(ClaimTypes.NameIdentifier, id.ToString()),
        new Claim(ClaimTypes.Role, role)
    }, "Bearer"));

    private static Mock<UserManager<ApplicationUser>> CreateManager()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        return new Mock<UserManager<ApplicationUser>>(store.Object, Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(), Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(), new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
    }
}
