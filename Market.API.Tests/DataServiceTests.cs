using Market.API.Application.Common.Models;
using Market.API.Persistence;
using Market.API.Persistence.Data;
using Market.API.Persistence.Identity;
using Microsoft.EntityFrameworkCore;

namespace Market.API.Tests;

public class DataServiceTests
{
    private static DataService CreateService()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new DataService(new AppDbContext(options));
    }

    private static RevokedToken Token(string jti, int daysFromNow = 1) => new()
    {
        Jti = jti,
        UserId = Guid.NewGuid(),
        ExpiresAt = DateTime.UtcNow.AddDays(daysFromNow),
        RevokedAt = DateTime.UtcNow
    };

    [Fact]
    public async Task Insert_Update_Delete_RoundTrip()
    {
        var svc = CreateService();
        await svc.InsertAsync(Token("a"));

        var loaded = await svc.GetByIdAsync<RevokedToken>("a");
        Assert.NotNull(loaded);

        loaded!.ExpiresAt = new DateTime(2030, 1, 1);
        await svc.UpdateAsync(loaded);
        Assert.Equal(new DateTime(2030, 1, 1), (await svc.FirstOrDefaultAsync<RevokedToken>(t => t.Jti == "a"))!.ExpiresAt);

        Assert.True(await svc.DeleteByIdAsync<RevokedToken>("a"));
        Assert.False(await svc.DeleteByIdAsync<RevokedToken>("a"));
        Assert.False(await svc.AnyAsync<RevokedToken>());
    }

    [Fact]
    public async Task GetPaged_ReturnsRequestedPageAndTotals()
    {
        var svc = CreateService();
        await svc.InsertRangeAsync(Enumerable.Range(1, 25).Select(i => Token($"t{i:00}")));

        var page = await svc.GetPagedAsync<RevokedToken>(
            new PagedRequest { PageNumber = 3, PageSize = 10 },
            orderBy: q => q.OrderBy(t => t.Jti));

        Assert.Equal(25, page.TotalCount);
        Assert.Equal(3, page.TotalPages);
        Assert.Equal(5, page.Items.Count);
        Assert.Equal("t21", page.Items[0].Jti);
        Assert.False(page.HasNextPage);
        Assert.True(page.HasPreviousPage);
    }

    [Fact]
    public async Task GetPaged_WithoutOrderBy_FallsBackToPrimaryKey()
    {
        var svc = CreateService();
        await svc.InsertRangeAsync(new[] { Token("b"), Token("c"), Token("a") });

        var page = await svc.GetPagedAsync<RevokedToken>(new PagedRequest { PageNumber = 1, PageSize = 2 });

        Assert.Equal(new[] { "a", "b" }, page.Items.Select(t => t.Jti));
    }

    [Theory]
    [InlineData("sp; DROP TABLE x")]
    [InlineData("a.b.c.d")]
    [InlineData("")]
    public async Task StoredProcedure_InvalidName_IsRejected(string name)
    {
        var svc = CreateService();
        await Assert.ThrowsAsync<ArgumentException>(() => svc.ExecuteStoredProcedureAsync(name));
    }

    [Fact]
    public async Task StoredProcedure_InvalidParameterName_IsRejected()
    {
        var svc = CreateService();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            svc.QueryStoredProcedureAsync<int>("dbo.Sp", new[] { new StoredProcedureParameter("x; --", 1) }));
    }

    [Fact]
    public void PagedRequest_ClampsValues()
    {
        var r = new PagedRequest { PageNumber = -4, PageSize = 100000 };
        Assert.Equal(1, r.PageNumber);
        Assert.Equal(PagedRequest.MaxPageSize, r.PageSize);
    }
}
