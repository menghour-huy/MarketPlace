using System.Net;
using System.Text;
using Market.Client.API.Admin;
using Market.Client.API.Handlers;
using Microsoft.AspNetCore.WebUtilities;

namespace Market.API.Tests;

public class AdminApiClientTests
{
    [Fact]
    public async Task GetUsers_SendsServerSideFiltersAndReadsWrappedPage()
    {
        var id = Guid.NewGuid();
        var handler = new CaptureHandler(_ => Json(HttpStatusCode.OK, $$"""
            {"success":true,"data":{"items":[{"id":"{{id}}","fullName":"User One","email":"user@example.test","userName":"user","roles":["PlatformSupport"],"isActive":true,"createdAt":"2026-01-01T00:00:00Z"}],"totalCount":21,"page":2,"pageSize":10},"errors":[]}
            """));
        var api = CreateClient(handler);

        var result = await api.GetUsersAsync(new(2, 10, "A & B", "PlatformSupport", "Active", "CreatedAt", true), CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.Equal(21, result.Data.TotalCount);
        Assert.Equal(id, Assert.Single(result.Data.Items).Id);
        Assert.Equal("/api/admin/users", handler.Uri!.AbsolutePath);
        var query = QueryHelpers.ParseQuery(handler.Uri.Query);
        Assert.Equal("2", query["page"].ToString());
        Assert.Equal("10", query["pageSize"].ToString());
        Assert.Equal("A & B", query["search"].ToString());
        Assert.Equal("PlatformSupport", query["role"].ToString());
        Assert.Equal("Active", query["status"].ToString());
        Assert.Equal("CreatedAt", query["sortBy"].ToString());
        Assert.Equal("true", query["descending"].ToString());
    }

    [Theory]
    [InlineData(true, "PUT")]
    [InlineData(false, "DELETE")]
    public async Task ChangeRole_UsesCorrectMethodAndDisablesMutationReplay(bool assign, string method)
    {
        var id = Guid.NewGuid();
        var handler = new CaptureHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var result = await CreateClient(handler).ChangeRoleAsync(id, "PlatformSupport", assign, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(method, handler.Method);
        Assert.Equal($"/api/admin/users/{id}/roles/PlatformSupport", handler.Uri!.AbsolutePath);
        Assert.True(handler.DisableReplay);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task GetUser_ForbiddenResponseIsSurfacedWithoutSensitiveResponseBody()
    {
        var handler = new CaptureHandler(_ => Json(HttpStatusCode.Forbidden, "{}"));
        var result = await CreateClient(handler).GetUserAsync(Guid.NewGuid(), CancellationToken.None);
        Assert.False(result.Succeeded);
        Assert.Equal(HttpStatusCode.Forbidden, result.StatusCode);
        Assert.Contains("not authorized", result.Error);
    }

    [Fact]
    public async Task UpdateStatus_ApiValidationErrorIsReturnedAndNotRetried()
    {
        var handler = new CaptureHandler(_ => Json(HttpStatusCode.Conflict, "{\"success\":false,\"errors\":[\"Last active SuperAdmin\"]}"));
        var result = await CreateClient(handler).UpdateStatusAsync(Guid.NewGuid(), false, CancellationToken.None);
        Assert.False(result.Succeeded);
        Assert.Equal(HttpStatusCode.Conflict, result.StatusCode);
        Assert.Contains("Last active SuperAdmin", result.Error);
        Assert.True(handler.DisableReplay);
        Assert.Equal(1, handler.Calls);
        Assert.Contains("\"isActive\":false", handler.Body);
    }

    private static AdminApiClient CreateClient(CaptureHandler handler) => new(new HttpClient(handler) { BaseAddress = new Uri("https://localhost/") });
    private static HttpResponseMessage Json(HttpStatusCode status, string body) => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class CaptureHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public Uri? Uri { get; private set; }
        public string? Method { get; private set; }
        public string? Body { get; private set; }
        public bool DisableReplay { get; private set; }
        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Uri = request.RequestUri;
            Method = request.Method.Method;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            DisableReplay = request.Options.TryGetValue(AuthHeaderHandler.DisableReplay, out var value) && value;
            return respond(request);
        }
    }
}
