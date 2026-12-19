using System.Net;
using Market.Client.API.Admin;
using Market.Client.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;

namespace Market.API.Tests;

public class AdminAccessFilterTests
{
    [Fact]
    public async Task ValidLiveAuthorization_AllowsAccessAndCachesOnlyWithinRequest()
    {
        var api = Api(new(true, new CurrentPermissions { IsSuperAdmin = false, PermissionCodes = ["users.view"] }, null, HttpStatusCode.OK));
        var context = Context();
        await new AdminAccessFilter(api.Object).OnAuthorizationAsync(context);
        await new AdminAccessFilter(api.Object).OnAuthorizationAsync(context);
        Assert.Null(context.Result);
        Assert.Equal("no-store", context.HttpContext.Response.Headers.CacheControl.ToString());
        api.Verify(a => a.GetCurrentPermissionsAsync(It.IsAny<CancellationToken>()), Times.Once);
        await new AdminAccessFilter(api.Object).OnAuthorizationAsync(Context());
        api.Verify(a => a.GetCurrentPermissionsAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, 401)]
    [InlineData(HttpStatusCode.Forbidden, 403)]
    [InlineData(HttpStatusCode.InternalServerError, 503)]
    public async Task LiveAuthorizationFailure_FailsClosed(HttpStatusCode status, int expected)
    {
        var api = Api(new(false, null, "Request failed", status));
        var context = Context();
        await new AdminAccessFilter(api.Object).OnAuthorizationAsync(context);
        Assert.Equal(expected, Assert.IsType<ContentResult>(context.Result).StatusCode);
    }

    [Fact]
    public async Task ExplicitDenialOrMalformedSuccess_DoesNotAllowAccess()
    {
        var denied = Context();
        await new AdminAccessFilter(Api(new(true, new CurrentPermissions { IsSuperAdmin = false, PermissionCodes = [] }, null, HttpStatusCode.OK)).Object).OnAuthorizationAsync(denied);
        Assert.Equal(403, Assert.IsType<ContentResult>(denied.Result).StatusCode);

        var malformed = Context();
        await new AdminAccessFilter(Api(new(true, new CurrentPermissions { IsSuperAdmin = false }, null, HttpStatusCode.OK)).Object).OnAuthorizationAsync(malformed);
        Assert.Equal(503, Assert.IsType<ContentResult>(malformed.Result).StatusCode);

        var super = Context();
        await new AdminAccessFilter(Api(new(true, new CurrentPermissions { IsSuperAdmin = true, PermissionCodes = [] }, null, HttpStatusCode.OK)).Object).OnAuthorizationAsync(super);
        Assert.Null(super.Result);
    }

    [Fact]
    public async Task UnexpectedFailuresAreNotConvertedToSuccessfulAuthorization()
    {
        var api = new Mock<IAdminApiClient>();
        api.Setup(a => a.GetCurrentPermissionsAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("failure"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new AdminAccessFilter(api.Object).OnAuthorizationAsync(Context()));
    }

    private static Mock<IAdminApiClient> Api(AdminApiResult<CurrentPermissions> result)
    {
        var api = new Mock<IAdminApiClient>();
        api.Setup(a => a.GetCurrentPermissionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return api;
    }

    private static AuthorizationFilterContext Context() => new(
        new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()),
        new List<IFilterMetadata>());
}
