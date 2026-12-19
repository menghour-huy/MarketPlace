using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Market.API.Application;
using Market.API.Application.Admin.Users;
using Market.API.Application.Common.Interfaces;
using Market.API.Controllers;
using Market.API.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Moq;

namespace Market.API.Tests;

public class AdminAuthorizationTests
{
    [Fact]
    public async Task DynamicPolicy_UsesLivePermissionService_NotRoleClaims()
    {
        var actor = Guid.NewGuid();
        var permissions = new Mock<IPermissionService>();
        permissions.Setup(p => p.HasPermissionAsync(actor, "users.view", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        permissions.Setup(p => p.HasPermissionAsync(actor, "roles.manage", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var collection = new ServiceCollection();
        collection.AddLogging();
        collection.AddSingleton(permissions.Object);
        collection.AddAuthorization(options => options.AddPolicy("named-framework-policy", policy => policy.RequireClaim("test")));
        collection.AddPermissionAuthorization();
        using var services = collection.BuildServiceProvider();
        var provider = services.GetRequiredService<IAuthorizationPolicyProvider>();
        var policy = await provider.GetPolicyAsync("users.view");
        var unknown = await provider.GetPolicyAsync("roles.manage");
        var named = await provider.GetPolicyAsync("named-framework-policy");
        Assert.NotNull(policy);
        Assert.NotNull(unknown);
        Assert.NotNull(named);
        Assert.Contains(named.Requirements, r => r is Microsoft.AspNetCore.Authorization.Infrastructure.ClaimsAuthorizationRequirement);
        using var scope = services.CreateScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var support = Principal(actor, "PlatformSupport", true);
        Assert.True((await authorization.AuthorizeAsync(support, null, policy.Requirements)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(support, null, unknown.Requirements)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(Principal(Guid.NewGuid(), "SuperAdmin", true), null, policy.Requirements)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(Principal(actor, "SuperAdmin", false), null, policy.Requirements)).Succeeded);
        permissions.Setup(p => p.HasPermissionAsync(actor, "users.view", It.IsAny<CancellationToken>())).ReturnsAsync(false);
        Assert.False((await authorization.AuthorizeAsync(support, null, policy.Requirements)).Succeeded);
    }

    [Fact]
    public async Task AdminAccess_ValidatesBearer_AndDelegatesLiveAccessCheck()
    {
        const string key = "admin-authorization-test-signing-key-123456";
        var allowed = Guid.NewGuid();
        var denied = Guid.NewGuid();
        var service = new Mock<IAdminUserService>();
        service.Setup(s => s.CheckAccessAsync(It.IsAny<CheckAdminAccess>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CheckAdminAccess request, CancellationToken _) => request.ActorId == allowed
                ? AdminResult.Ok(new { allowed = true }) : AdminResult.Error(403, "Forbidden"));
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllers().AddApplicationPart(typeof(AdminController).Assembly);
        builder.Services.AddApplication();
        builder.Services.AddSingleton(service.Object);
        builder.Services.AddSingleton(new Mock<IPermissionService>().Object);
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = false, ValidateAudience = false, ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key))
            });
        builder.Services.AddPermissionAuthorization();
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/access")).StatusCode);
        client.DefaultRequestHeaders.Authorization = Token(key, allowed, "PlatformSupport");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/access")).StatusCode);
        client.DefaultRequestHeaders.Authorization = Token(key, denied, "SuperAdmin");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/access")).StatusCode);
        client.DefaultRequestHeaders.Authorization = Token("wrong-authorization-test-signing-key-123456", allowed, "SuperAdmin");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/access")).StatusCode);
    }

    private static ClaimsPrincipal Principal(Guid id, string role, bool authenticated) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Role, role)], authenticated ? "test" : null));

    private static AuthenticationHeaderValue Token(string key, Guid id, string role)
    {
        var token = new JwtSecurityToken(
            claims: [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Role, role)],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
        return new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
    }
}
