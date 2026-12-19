using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Market.API.Application;
using Market.API.Application.Admin.Users;
using Market.API.Application.Common.Authorization;
using Market.API.Application.Common.Interfaces;
using Market.API.Security;
using Market.API.Controllers;
using Market.API.Filters;
using Market.Shared.Contracts.Admin;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Moq;

namespace Market.API.Tests;

public class AdminUsersApiTests
{
    private const string SigningKey = "admin-users-test-signing-key-with-adequate-length";

    [Fact]
    public async Task AdminEndpoints_RejectAnonymousAndOrdinaryUsers_AndReturnWrappedPageForAdmin()
    {
        var actor = Guid.NewGuid();
        var target = Guid.NewGuid();
        var service = new Mock<IAdminUserService>();
        service.Setup(s => s.ListAsync(It.IsAny<ListAdminUsers>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AdminResult.Ok(new AdminUserPage(
                [new(target, "Test User", "test@example.test", "testuser", [PlatformRoles.Customer], true, DateTime.UtcNow, null)], 1, 2, 10)));
        await using var app = await StartAsync(service.Object, actor);
        using var client = Client(app);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/users")).StatusCode);
        client.DefaultRequestHeaders.Authorization = Token(Guid.NewGuid(), PlatformRoles.Customer);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/users")).StatusCode);
        service.Verify(s => s.ListAsync(It.IsAny<ListAdminUsers>(), It.IsAny<CancellationToken>()), Times.Never);

        client.DefaultRequestHeaders.Authorization = Token(actor, PlatformRoles.PlatformAdmin);
        var response = await client.GetAsync("/api/admin/users?page=2&pageSize=10&search=Test&role=Customer&status=Active&sortBy=CreatedAt&descending=true");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(document.RootElement.GetProperty("success").GetBoolean());
        var data = document.RootElement.GetProperty("data");
        Assert.Equal(1, data.GetProperty("totalCount").GetInt32());
        Assert.Equal(target, data.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.False(data.GetProperty("items")[0].TryGetProperty("passwordHash", out _));
        service.Verify(s => s.ListAsync(It.Is<ListAdminUsers>(r => r.ActorId == actor && r.Page == 2 && r.PageSize == 10 && r.Search == "Test" && r.Role == "Customer" && r.Status == "Active" && r.SortBy == "CreatedAt" && r.Descending), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AdminEndpoints_MapStatusAndRoleCommandsAndSurfaceConflicts()
    {
        var actor = Guid.NewGuid();
        var target = Guid.NewGuid();
        var service = new Mock<IAdminUserService>();
        service.Setup(s => s.UpdateStatusAsync(It.IsAny<UpdateAdminUserStatus>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AdminResult.Error(409, "The last active SuperAdmin cannot be deactivated."));
        service.Setup(s => s.ChangeRoleAsync(It.IsAny<ChangeAdminUserRole>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AdminResult.Ok(new { changed = true }));
        await using var app = await StartAsync(service.Object, actor);
        using var client = Client(app);
        client.DefaultRequestHeaders.Authorization = Token(actor, PlatformRoles.SuperAdmin);

        var status = await client.PutAsJsonAsync($"/api/admin/users/{target}/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.Conflict, status.StatusCode);
        Assert.Contains("last active SuperAdmin", await status.Content.ReadAsStringAsync());
        service.Verify(s => s.UpdateStatusAsync(It.Is<UpdateAdminUserStatus>(r => r.ActorId == actor && r.UserId == target && r.Status.IsActive == false), It.IsAny<CancellationToken>()), Times.Once);

        Assert.Equal(HttpStatusCode.OK, (await client.PutAsync($"/api/admin/users/{target}/roles/PlatformSupport", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/admin/users/{target}/roles/PlatformSupport")).StatusCode);
        service.Verify(s => s.ChangeRoleAsync(It.Is<ChangeAdminUserRole>(r => r.ActorId == actor && r.UserId == target && r.Role == PlatformRoles.PlatformSupport && r.Assign), It.IsAny<CancellationToken>()), Times.Once);
        service.Verify(s => s.ChangeRoleAsync(It.Is<ChangeAdminUserRole>(r => r.ActorId == actor && r.UserId == target && r.Role == PlatformRoles.PlatformSupport && !r.Assign), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SupportWithViewPermission_CanReadButCannotWrite()
    {
        var actor = Guid.NewGuid();
        var target = Guid.NewGuid();
        var service = new Mock<IAdminUserService>();
        service.Setup(s => s.ListAsync(It.IsAny<ListAdminUsers>(), It.IsAny<CancellationToken>())).ReturnsAsync(AdminResult.Ok(new { }));
        service.Setup(s => s.GetAsync(It.IsAny<GetAdminUser>(), It.IsAny<CancellationToken>())).ReturnsAsync(AdminResult.Ok(new { }));
        await using var app = await StartAsync(service.Object, actor, "users.view");
        using var client = Client(app);
        client.DefaultRequestHeaders.Authorization = Token(actor, PlatformRoles.PlatformSupport);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/admin/users/{target}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/admin/users/{target}/profile", new { fullName = "Name", email = "a@b.test", userName = "name" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/admin/users/{target}/status", new { isActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsync($"/api/admin/users/{target}/roles/Customer", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/admin/users/{target}/roles/Customer")).StatusCode);
        service.Verify(s => s.UpdateStatusAsync(It.IsAny<UpdateAdminUserStatus>(), It.IsAny<CancellationToken>()), Times.Never);
        service.Verify(s => s.ChangeRoleAsync(It.IsAny<ChangeAdminUserRole>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static async Task<WebApplication> StartAsync(IAdminUserService service, Guid allowedActor, string? onlyPermission = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllers(options => options.Filters.Add<ApiResponseWrapperFilter>())
            .AddApplicationPart(typeof(AdminUsersController).Assembly);
        builder.Services.AddApplication();
        builder.Services.AddSingleton(service);
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey))
            });
        var permissions = new Mock<IPermissionService>();
        permissions.Setup(p => p.HasPermissionAsync(allowedActor, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string code, CancellationToken _) => onlyPermission is null || code == onlyPermission);
        builder.Services.AddSingleton(permissions.Object);
        builder.Services.AddPermissionAuthorization();
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private static HttpClient Client(WebApplication app) => new()
    {
        BaseAddress = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single())
    };

    private static AuthenticationHeaderValue Token(Guid id, string role)
    {
        var token = new JwtSecurityToken(
            claims: [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Role, role)],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256));
        return new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
    }
}
