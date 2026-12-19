using Market.Client.API.Admin;

namespace Market.Client.Filters;

public static class CurrentPermissionContext
{
    private static readonly object CacheKey = new();

    public static async Task<AdminApiResult<CurrentPermissions>> GetAsync(HttpContext context, IAdminApiClient api)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (context.Items.TryGetValue(CacheKey, out var cached) && cached is AdminApiResult<CurrentPermissions> result)
            return result;

        result = await api.GetCurrentPermissionsAsync(context.RequestAborted);
        if (result.Succeeded && (result.Data?.IsSuperAdmin is null || result.Data.PermissionCodes is null || result.Data.PermissionCodes.Any(string.IsNullOrWhiteSpace)))
            result = new(false, null, "The permission service returned an invalid response.", result.StatusCode);
        context.Items[CacheKey] = result;
        return result;
    }
}
