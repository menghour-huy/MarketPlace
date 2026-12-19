using System.Net;
using Market.Client.API.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Market.Client.Filters;

public sealed class AdminAccessFilter(IAdminApiClient api) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        var result = await CurrentPermissionContext.GetAsync(context.HttpContext, api);
        if (result.Succeeded && result.Data is not null)
        {
            if (result.Data.IsSuperAdmin == true || result.Data.PermissionCodes!.Count > 0) return;
            context.Result = Failure(StatusCodes.Status403Forbidden);
            return;
        }

        var statusCode = result.StatusCode switch
        {
            HttpStatusCode.Unauthorized => StatusCodes.Status401Unauthorized,
            HttpStatusCode.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status503ServiceUnavailable
        };
        context.Result = Failure(statusCode);
    }

    private static ContentResult Failure(int statusCode) => new()
    {
        StatusCode = statusCode,
        ContentType = "text/plain; charset=utf-8",
        Content = statusCode switch
        {
            StatusCodes.Status401Unauthorized => "Authentication failed. Please sign in again.",
            StatusCodes.Status403Forbidden => "You are not authorized to access administration.",
            _ => "Administration access could not be verified. Please try again later."
        }
    };
}
