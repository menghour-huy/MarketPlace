using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Market.Client.API.Handlers;
using Microsoft.AspNetCore.WebUtilities;

namespace Market.Client.API.Admin;

public sealed class AdminUser
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string UserName { get; set; } = "";
    public List<string> Roles { get; set; } = new();
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}

public sealed class AdminUserPage
{
    public List<AdminUser> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public sealed record AdminUserQuery(int Page, int PageSize, string? Search, string? Role, string? Status, string SortBy, bool Descending);
public sealed record AdminProfileRequest(string FullName, string Email, string UserName);
public sealed record AdminApiResult<T>(bool Succeeded, T? Data, string? Error, HttpStatusCode? StatusCode);
public sealed class AdminAccess { public bool? Allowed { get; set; } }

public interface IAdminApiClient
{
    Task<AdminApiResult<AdminAccess>> GetAccessAsync(CancellationToken cancellationToken);
    Task<AdminApiResult<CurrentPermissions>> GetCurrentPermissionsAsync(CancellationToken cancellationToken);
    Task<AdminApiResult<List<PermissionRole>>> GetPermissionRolesAsync(CancellationToken cancellationToken);
    Task<AdminApiResult<List<PermissionItem>>> GetPermissionCatalogAsync(CancellationToken cancellationToken);
    Task<AdminApiResult<RolePermissions>> GetRolePermissionsAsync(Guid roleId, CancellationToken cancellationToken);
    Task<AdminApiResult<RolePermissions>> ReplaceRolePermissionsAsync(Guid roleId, IReadOnlyCollection<Guid> permissionIds, CancellationToken cancellationToken);
    Task<AdminApiResult<AdminUserPage>> GetUsersAsync(AdminUserQuery query, CancellationToken cancellationToken);
    Task<AdminApiResult<AdminUser>> GetUserAsync(Guid id, CancellationToken cancellationToken);
    Task<AdminApiResult<object>> UpdateProfileAsync(Guid id, AdminProfileRequest profile, CancellationToken cancellationToken);
    Task<AdminApiResult<object>> UpdateStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken);
    Task<AdminApiResult<object>> ChangeRoleAsync(Guid id, string role, bool assign, CancellationToken cancellationToken);
}

public sealed class AdminApiClient(HttpClient http) : IAdminApiClient
{
    public Task<AdminApiResult<AdminAccess>> GetAccessAsync(CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "api/admin/access");
        request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true };
        return SendAsync<AdminAccess>(request, true, cancellationToken);
    }

    public Task<AdminApiResult<CurrentPermissions>> GetCurrentPermissionsAsync(CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "api/admin/permissions/current");
        request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true };
        return SendAsync<CurrentPermissions>(request, true, cancellationToken);
    }

    public Task<AdminApiResult<List<PermissionRole>>> GetPermissionRolesAsync(CancellationToken cancellationToken) =>
        SendAsync<List<PermissionRole>>(new HttpRequestMessage(HttpMethod.Get, "api/admin/permissions/roles"), true, cancellationToken);

    public Task<AdminApiResult<List<PermissionItem>>> GetPermissionCatalogAsync(CancellationToken cancellationToken) =>
        SendAsync<List<PermissionItem>>(new HttpRequestMessage(HttpMethod.Get, "api/admin/permissions/catalog"), true, cancellationToken);

    public Task<AdminApiResult<RolePermissions>> GetRolePermissionsAsync(Guid roleId, CancellationToken cancellationToken) =>
        SendAsync<RolePermissions>(new HttpRequestMessage(HttpMethod.Get, $"api/admin/permissions/roles/{roleId}"), true, cancellationToken);

    public Task<AdminApiResult<RolePermissions>> ReplaceRolePermissionsAsync(Guid roleId, IReadOnlyCollection<Guid> permissionIds, CancellationToken cancellationToken) =>
        SendAsync<RolePermissions>(new HttpRequestMessage(HttpMethod.Put, $"api/admin/permissions/roles/{roleId}") { Content = JsonContent.Create(new { permissionIds }) }, true, cancellationToken);

    public Task<AdminApiResult<AdminUserPage>> GetUsersAsync(AdminUserQuery query, CancellationToken cancellationToken)
    {
        var url = QueryHelpers.AddQueryString("api/admin/users", new Dictionary<string, string?>
        {
            ["page"] = query.Page.ToString(), ["pageSize"] = query.PageSize.ToString(),
            ["search"] = query.Search ?? "", ["role"] = query.Role ?? "", ["status"] = query.Status ?? "",
            ["sortBy"] = query.SortBy, ["descending"] = query.Descending ? "true" : "false"
        });
        return SendAsync<AdminUserPage>(new HttpRequestMessage(HttpMethod.Get, url), true, cancellationToken);
    }

    public Task<AdminApiResult<AdminUser>> GetUserAsync(Guid id, CancellationToken cancellationToken) =>
        SendAsync<AdminUser>(new HttpRequestMessage(HttpMethod.Get, $"api/admin/users/{id}"), true, cancellationToken);

    public Task<AdminApiResult<object>> UpdateProfileAsync(Guid id, AdminProfileRequest profile, CancellationToken cancellationToken) =>
        SendAsync<object>(new HttpRequestMessage(HttpMethod.Put, $"api/admin/users/{id}/profile") { Content = JsonContent.Create(profile) }, false, cancellationToken);

    public Task<AdminApiResult<object>> UpdateStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken) =>
        SendAsync<object>(new HttpRequestMessage(HttpMethod.Put, $"api/admin/users/{id}/status") { Content = JsonContent.Create(new { isActive }) }, false, cancellationToken);

    public Task<AdminApiResult<object>> ChangeRoleAsync(Guid id, string role, bool assign, CancellationToken cancellationToken) =>
        SendAsync<object>(new HttpRequestMessage(assign ? HttpMethod.Put : HttpMethod.Delete, $"api/admin/users/{id}/roles/{Uri.EscapeDataString(role)}"), false, cancellationToken);

    private async Task<AdminApiResult<T>> SendAsync<T>(HttpRequestMessage request, bool requireData, CancellationToken cancellationToken)
    {
        using (request)
        {
            if (request.Method != HttpMethod.Get) request.Options.Set(AuthHeaderHandler.DisableReplay, true);
            try
            {
                using var response = await http.SendAsync(request, cancellationToken);
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                    return new(false, default, "Your API session has expired. Please sign in again.", response.StatusCode);
                if (response.StatusCode == HttpStatusCode.Forbidden)
                    return new(false, default, "You are not authorized to perform this action.", response.StatusCode);

                ApiResponse<T>? payload = null;
                try
                {
                    if (response.Content.Headers.ContentLength != 0)
                        payload = await response.Content.ReadFromJsonAsync<ApiResponse<T>>(cancellationToken: cancellationToken);
                }
                catch (JsonException) { }
                catch (NotSupportedException) { }

                if (!response.IsSuccessStatusCode || payload?.Success == false)
                {
                    var errors = payload?.Errors?.Where(e => !string.IsNullOrWhiteSpace(e)).ToArray();
                    var error = errors?.Length > 0 ? string.Join(" ", errors) : payload?.Message;
                    return new(false, default, string.IsNullOrWhiteSpace(error) ? $"The API request failed (HTTP {(int)response.StatusCode})." : error, response.StatusCode);
                }
                if (requireData && (payload is null || payload.Data is null))
                    return new(false, default, "The API returned an invalid response.", response.StatusCode);
                if (payload is null && response.StatusCode != HttpStatusCode.NoContent)
                    return new(false, default, "The API returned an invalid response. Check the current state before trying again.", response.StatusCode);
                return new(true, payload is null ? default : payload.Data, null, response.StatusCode);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new(false, default, "The request timed out. Check the current state before retrying a change.", null);
            }
            catch (HttpRequestException)
            {
                return new(false, default, "Could not reach the API. Check the current state before retrying a change.", null);
            }
        }
    }

    private sealed class ApiResponse<T>
    {
        public bool Success { get; set; }
        public string? Message { get; set; }
        public T? Data { get; set; }
        public List<string>? Errors { get; set; }
    }
}
