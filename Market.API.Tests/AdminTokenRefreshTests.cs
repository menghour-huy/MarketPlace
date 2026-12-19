using System.Net;
using System.Text;
using Market.Client.API.Admin;
using Market.Client.API.Handlers;
using Microsoft.AspNetCore.Http;
using Moq;

namespace Market.API.Tests;

public class AdminTokenRefreshTests
{
    [Fact]
    public async Task AccessCheck_RefreshesExpiredTokenBeforeRetryingSafeGet()
    {
        var session = new TestSession();
        session.SetString("AccessToken", "old-access");
        session.SetString("RefreshToken", "old-refresh");
        var context = new DefaultHttpContext { Session = session };
        var accessTokens = new List<string?>();
        var apiHandler = new StubHandler((request, _) =>
        {
            accessTokens.Add(request.Headers.Authorization?.Parameter);
            return accessTokens.Count == 1
                ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                : Json(HttpStatusCode.OK, "{\"success\":true,\"data\":{\"allowed\":true}}");
        });
        var refreshCalls = 0;
        var refreshHandler = new StubHandler((_, _) =>
        {
            refreshCalls++;
            return Json(HttpStatusCode.OK, "{\"success\":true,\"data\":{\"token\":\"new-access\",\"expiresAt\":\"2030-01-01T00:00:00Z\",\"refreshToken\":\"new-refresh\",\"refreshTokenExpiresAt\":\"2030-01-02T00:00:00Z\",\"email\":\"user@example.test\",\"fullName\":\"User\",\"roles\":[]}}");
        });
        var api = CreateClient(context, apiHandler, refreshHandler);

        var result = await api.GetAccessAsync(CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.True(result.Data!.Allowed);
        Assert.Equal(new[] { "old-access", "new-access" }, accessTokens);
        Assert.Equal("new-access", session.GetString("AccessToken"));
        Assert.Equal("new-refresh", session.GetString("RefreshToken"));
        Assert.Equal(1, refreshCalls);
    }

    [Fact]
    public async Task Mutation_UnauthorizedResponseIsNotReplayed()
    {
        var session = new TestSession();
        session.SetString("AccessToken", "old-access");
        session.SetString("RefreshToken", "old-refresh");
        var context = new DefaultHttpContext { Session = session };
        var apiCalls = 0;
        var refreshCalls = 0;
        var apiHandler = new StubHandler((_, _) => { apiCalls++; return new HttpResponseMessage(HttpStatusCode.Unauthorized); });
        var refreshHandler = new StubHandler((_, _) => { refreshCalls++; return new HttpResponseMessage(HttpStatusCode.OK); });

        var result = await CreateClient(context, apiHandler, refreshHandler).UpdateStatusAsync(Guid.NewGuid(), false, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode);
        Assert.Equal(1, apiCalls);
        Assert.Equal(0, refreshCalls);
    }

    private static AdminApiClient CreateClient(HttpContext context, HttpMessageHandler apiHandler, HttpMessageHandler refreshHandler)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient("RefreshClient")).Returns(() => new HttpClient(refreshHandler, disposeHandler: false));
        var auth = new AuthHeaderHandler(new HttpContextAccessor { HttpContext = context }, factory.Object) { InnerHandler = apiHandler };
        return new AdminApiClient(new HttpClient(auth) { BaseAddress = new Uri("https://localhost/") });
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request, cancellationToken));
    }

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> values = new();
        public bool IsAvailable => true;
        public string Id => "test";
        public IEnumerable<string> Keys => values.Keys;
        public void Clear() => values.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => values.Remove(key);
        public void Set(string key, byte[] value) => values[key] = value;
        public bool TryGetValue(string key, out byte[] value) => values.TryGetValue(key, out value!);
    }
}
