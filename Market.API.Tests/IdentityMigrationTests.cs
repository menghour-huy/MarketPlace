using Market.API.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Market.API.Tests;

public class IdentityMigrationTests
{
    [Fact]
    public void IdentityMigration_IdempotentScriptUsesCoreHistoryAndDefersRoleUpdate()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=MigrationTest;Trusted_Connection=True;TrustServerCertificate=True"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddPersistence(configuration);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var script = db.GetService<IMigrator>().GenerateScript(
            "20260813132533_AddUserProfileCoveringIndex",
            "20261113000855_Phase1IdentityFoundation",
            MigrationsSqlGenerationOptions.Idempotent);

        Assert.Contains("[core].[__EFMigrationsHistory]", script);
        Assert.Contains("ALTER TABLE [core].[tbl_Roles] ADD [NormalizedName]", script);
        Assert.Contains("EXEC(N'UPDATE tr", script);
        Assert.Contains("tr.[Name] = ar.[Name]", script);
        Assert.Contains("tr.[NormalizedName] = ar.[NormalizedName]", script);
        Assert.Contains("tr.[ConcurrencyStamp] = ar.[ConcurrencyStamp]", script);
        Assert.Contains("Cannot migrate roles: AspNetRoles contains roles missing from core.tbl_Roles.", script);
        Assert.True(script.IndexOf("EXEC(N'UPDATE tr", StringComparison.Ordinal) <
            script.IndexOf("DROP TABLE [AspNetRoles]", StringComparison.Ordinal));
    }
}
