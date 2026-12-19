using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Market.API.Application;
using Market.API.Application.Common.Authorization;
using Market.API.Controllers;
using Market.API.Filters;
using Market.API.Persistence;
using Market.API.Persistence.Identity;
using Market.API.Security;
using Market.Client.API.Admin;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Market.API.Tests;

public class AdminUsersEndToEndTests
{
    private const string SigningKey = "admin-end-to-end-test-signing-key-with-adequate-length";

    [SqlServerFact]
    public async Task AdminClient_UsesRealApiAndIdentityStore_WithLiveAuthorization()
    {
        await using var test = await TestDatabase.CreateAsync();
        var super = await test.AddUser("Admin Person", PlatformRoles.SuperAdmin);
        var customer = await test.AddUser("Search Target", PlatformRoles.Customer);
        string? connectionString;
        await using (var scope = test.Services.CreateAsyncScope())
            connectionString = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString();

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllers(options => options.Filters.Add<ApiResponseWrapperFilter>())
            .AddApplicationPart(typeof(AdminUsersController).Assembly);
        builder.Services.AddApplication();
        builder.Services.AddPersistence(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connectionString
        }).Build());
        builder.Services.AddIdentity<ApplicationUser, ApplicationRole>(options => options.User.RequireUniqueEmail = true)
            .AddEntityFrameworkStores<AppDbContext>();
        builder.Services.AddScoped<ActiveUserClaimsValidator>();
        builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        }).AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey))
            };
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var validator = context.HttpContext.RequestServices.GetRequiredService<ActiveUserClaimsValidator>();
                    if (!await validator.ValidateAsync(context.Principal)) context.Fail("Invalid account.");
                }
            };
        });
        builder.Services.AddPermissionAuthorization();
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var http = new HttpClient { BaseAddress = new Uri(address) };
        http.DefaultRequestHeaders.Authorization = Token(super, PlatformRoles.SuperAdmin);
        var client = new AdminApiClient(http);

        var page = await client.GetUsersAsync(new(1, 10, "Search", PlatformRoles.Customer, "Active", "Name", false), default);
        Assert.True(page.Succeeded, page.Error);
        Assert.Equal(customer, Assert.Single(page.Data!.Items).Id);
        var assign = await client.ChangeRoleAsync(customer, PlatformRoles.PlatformSupport, true, default);
        Assert.True(assign.Succeeded, assign.Error);
        var support = await client.GetUsersAsync(new(1, 10, null, PlatformRoles.PlatformSupport, "Active", "CreatedAt", true), default);
        Assert.True(support.Succeeded, support.Error);
        Assert.Equal(customer, Assert.Single(support.Data!.Items).Id);

        var roles = await client.GetPermissionRolesAsync(default);
        Assert.True(roles.Succeeded, roles.Error);
        Assert.Equal(PlatformRoles.All.OrderBy(r => r), roles.Data!.Select(r => r.Name).OrderBy(r => r));
        var groupsResponse = await http.GetAsync("/api/admin/permissions/catalog/groups");
        Assert.Equal(HttpStatusCode.OK, groupsResponse.StatusCode);
        using var groups = JsonDocument.Parse(await groupsResponse.Content.ReadAsStringAsync());
        Assert.Contains(groups.RootElement.GetProperty("data").EnumerateArray(), g =>
            g.GetProperty("module").GetString() == "users" && g.GetProperty("permissions").EnumerateArray().Any(p => p.GetProperty("code").GetString() == "users.view"));
        var supportRole = Assert.Single(roles.Data!, r => r.Name == PlatformRoles.PlatformSupport);
        var original = await client.GetRolePermissionsAsync(supportRole.Id, default);
        Assert.True(original.Succeeded, original.Error);
        var originalIds = original.Data!.Permissions!.Select(p => p.Id).ToArray();
        Assert.Contains(original.Data.Permissions!, p => p.Code == "users.view");

        http.DefaultRequestHeaders.Authorization = Token(customer, PlatformRoles.SuperAdmin);
        Assert.True((await client.GetUsersAsync(new(1, 10, null, null, null, "Name", false), default)).Succeeded);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetPermissionRolesAsync(default)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.UpdateStatusAsync(customer, false, default)).StatusCode);
        http.DefaultRequestHeaders.Authorization = Token(super, PlatformRoles.SuperAdmin);
        var withoutUsersView = original.Data.Permissions!.Where(p => p.Code != "users.view").Select(p => p.Id).ToArray();
        Assert.True((await client.ReplaceRolePermissionsAsync(supportRole.Id, withoutUsersView, default)).Succeeded);
        http.DefaultRequestHeaders.Authorization = Token(customer, PlatformRoles.SuperAdmin);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetUsersAsync(new(1, 10, null, null, null, "Name", false), default)).StatusCode);
        http.DefaultRequestHeaders.Authorization = Token(super, PlatformRoles.SuperAdmin);
        Assert.True((await client.ReplaceRolePermissionsAsync(supportRole.Id, originalIds, default)).Succeeded);
        http.DefaultRequestHeaders.Authorization = Token(customer, PlatformRoles.SuperAdmin);
        Assert.True((await client.GetUsersAsync(new(1, 10, null, null, null, "Name", false), default)).Succeeded);
        http.DefaultRequestHeaders.Authorization = Token(super, PlatformRoles.SuperAdmin);
        var deactivated = await client.UpdateStatusAsync(customer, false, default);
        Assert.True(deactivated.Succeeded, deactivated.Error);

        http.DefaultRequestHeaders.Authorization = Token(customer, PlatformRoles.SuperAdmin);
        var inactive = await client.GetUsersAsync(new(1, 10, null, null, null, "Name", false), default);
        Assert.Equal(HttpStatusCode.Unauthorized, inactive.StatusCode);
        http.DefaultRequestHeaders.Authorization = Token(super, PlatformRoles.SuperAdmin);
        var reactivate = await client.UpdateStatusAsync(customer, true, default);
        Assert.True(reactivate.Succeeded, reactivate.Error);
        var removeSupport = await client.ChangeRoleAsync(customer, PlatformRoles.PlatformSupport, false, default);
        Assert.True(removeSupport.Succeeded, removeSupport.Error);
        http.DefaultRequestHeaders.Authorization = Token(customer, PlatformRoles.SuperAdmin);
        var forgedRole = await client.GetUsersAsync(new(1, 10, null, null, null, "Name", false), default);
        Assert.Equal(HttpStatusCode.Forbidden, forgedRole.StatusCode);
    }

    private static AuthenticationHeaderValue Token(Guid userId, string role)
    {
        var token = new JwtSecurityToken(
            claims: [new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim(ClaimTypes.Role, role)],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256));
        return new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
    }
}
