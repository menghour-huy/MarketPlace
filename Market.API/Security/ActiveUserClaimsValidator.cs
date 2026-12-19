using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Market.API.Persistence.Identity;
using Microsoft.AspNetCore.Identity;

namespace Market.API.Security;

public sealed class ActiveUserClaimsValidator
{
    private readonly UserManager<ApplicationUser> _users;

    public ActiveUserClaimsValidator(UserManager<ApplicationUser> users) => _users = users;

    public async Task<bool> ValidateAsync(ClaimsPrincipal? principal)
    {
        if (principal?.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated ||
            principal.HasClaim("token_type", "refresh"))
            return false;

        var subject = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(subject, out var userId))
            return false;

        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
            return false;

        var roles = await _users.GetRolesAsync(user);
        foreach (var claim in identity.FindAll(identity.RoleClaimType).ToArray())
            identity.RemoveClaim(claim);
        foreach (var role in roles)
            identity.AddClaim(new Claim(identity.RoleClaimType, role));

        return true;
    }
}
