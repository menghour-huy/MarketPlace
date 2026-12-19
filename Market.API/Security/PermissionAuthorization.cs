using System.Security.Claims;
using Market.API.Application.Common.Interfaces;
using Market.API.Application.Common.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Market.API.Security;

public sealed record PermissionRequirement(string Code) : IAuthorizationRequirement;

public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public const string Prefix = "Permission:";

    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        var prefixed = policyName.StartsWith(Prefix, StringComparison.Ordinal);
        var code = prefixed ? policyName[Prefix.Length..] : policyName;
        if (PlatformPermissionCodes.ById.Values.Contains(code, StringComparer.Ordinal))
            return new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(code)).Build();

        if (!prefixed)
        {
            var named = await base.GetPolicyAsync(policyName);
            if (named is not null) return named;
        }

        // Unknown policy names are denied even if an authorization handler would accept them.
        return new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
            .AddRequirements(new UnknownPermissionRequirement()).Build();
    }

    private sealed class UnknownPermissionRequirement : IAuthorizationRequirement;

}

public sealed class PermissionAuthorizationHandler(IPermissionService permissions) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var subject = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        var ct = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        if (context.User.Identity?.IsAuthenticated == true && Guid.TryParse(subject, out var actorId) &&
            PlatformPermissionCodes.ById.Values.Contains(requirement.Code, StringComparer.Ordinal) &&
            await permissions.HasPermissionAsync(actorId, requirement.Code, ct))
            context.Succeed(requirement);
    }
}

public static class PermissionAuthorizationExtensions
{
    public static IServiceCollection AddPermissionAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        return services;
    }
}
