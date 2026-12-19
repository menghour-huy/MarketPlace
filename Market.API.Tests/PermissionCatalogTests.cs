using System.Text.RegularExpressions;
using Market.API.Domain.Permissions;
using Market.API.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Market.API.Tests;

public class PermissionCatalogTests
{
    private static readonly string[] StoreCodes =
    [
        "products.view", "products.create", "products.update", "products.delete",
        "orders.view", "orders.update",
        "staff.view", "staff.invite", "staff.manage",
        "roles.view", "roles.manage", "settings.manage"
    ];

    private static readonly string[] PlatformCodes =
    [
        "dashboard.view", "users.view", "users.create", "users.update", "users.deactivate",
        "roles.view", "roles.create", "roles.update", "roles.delete", "roles.assign",
        "stores.view", "stores.create", "stores.update", "stores.delete",
        "products.view", "products.manage", "orders.view", "orders.manage",
        "support.view", "support.manage", "settings.view", "settings.manage"
    ];

    [Fact]
    public void PermissionCode_HasUniqueDatabaseIndex()
    {
        using var db = CreateSqlServerContext();
        var entity = db.Model.FindEntityType(typeof(Permission))!;
        var index = Assert.Single(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual([nameof(Permission.Code)]));

        Assert.True(index.IsUnique);
        var script = db.Database.GenerateCreateScript();
        Assert.Contains("CREATE UNIQUE INDEX [IX_tbl_Permissions_Code] ON [core].[tbl_Permissions] ([Code])", script);
    }

    [Fact]
    public void PermissionSeeds_AreStableUniqueAndIdempotentOnRepeatedInitialization()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        Dictionary<string, Guid> first;
        using (var db = new AppDbContext(options))
        {
            Assert.True(db.Database.EnsureCreated());
            first = db.Permissions.ToDictionary(p => p.Code, p => p.Id);
        }

        using (var db = new AppDbContext(options))
        {
            Assert.False(db.Database.EnsureCreated());
            var permissions = db.Permissions.ToList();
            Assert.Equal(StoreCodes.Union(PlatformCodes).OrderBy(c => c), permissions.Select(p => p.Code).OrderBy(c => c));
            Assert.Equal(permissions.Count, permissions.Select(p => p.Id).Distinct().Count());
            Assert.All(permissions, p => Assert.Equal(first[p.Code], p.Id));
        }

        using var sqlDb = CreateSqlServerContext();
        Assert.False(sqlDb.Database.HasPendingModelChanges());
    }

    [Fact]
    public void PermissionMigration_IsAdditiveAndGuardedByMigrationHistory()
    {
        using var db = CreateSqlServerContext();
        var script = db.GetService<IMigrator>().GenerateScript(
            "20261219025735_AddRevokedTokens",
            "20261219063640_PermissionCatalog",
            MigrationsSqlGenerationOptions.Idempotent);

        Assert.Contains("20261219063640_PermissionCatalog", script);
        Assert.Contains("[core].[__EFMigrationsHistory]", script);
        Assert.Contains("CREATE TABLE [core].[tbl_Permissions]", script);
        Assert.Contains("CREATE UNIQUE INDEX [IX_tbl_Permissions_Code]", script);
        Assert.Contains("NOT EXISTS", script);
        Assert.DoesNotContain("DROP TABLE", script);
        Assert.DoesNotContain("ALTER TABLE", script);
        Assert.All(StoreCodes, code => Assert.Contains(code, script));
    }

    [SqlServerPermissionFact]
    public void PermissionMigration_OnSqlServer_IsIdempotentAndRejectsDuplicateCodes()
    {
        var connectionString = new SqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("MARKET_TEST_SQLSERVER"))
        {
            InitialCatalog = "tempdb",
            Pooling = false
        };
        using var connection = new SqlConnection(connectionString.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE #PermissionMigrationHistory (MigrationId nvarchar(150) NOT NULL PRIMARY KEY, ProductVersion nvarchar(32) NOT NULL)";
        command.ExecuteNonQuery();

        using var db = CreateSqlServerContext();
        var script = db.GetService<IMigrator>().GenerateScript(
            "20261219025735_AddRevokedTokens",
            "20261219063640_PermissionCatalog",
            MigrationsSqlGenerationOptions.Idempotent)
            .Replace("[core].[__EFMigrationsHistory]", "[#PermissionMigrationHistory]")
            .Replace("[core].[tbl_Permissions]", "[#PermissionCatalog]")
            .Replace("CONSTRAINT [PK_tbl_Permissions] ", "");

        for (var i = 0; i < 2; i++)
        {
            foreach (var batch in Regex.Split(script, @"(?im)^\s*GO\s*$"))
            {
                if (string.IsNullOrWhiteSpace(batch)) continue;
                command.CommandText = batch;
                command.ExecuteNonQuery();
            }
        }

        command.CommandText = "SELECT COUNT(*) FROM #PermissionCatalog";
        Assert.Equal(12, (int)command.ExecuteScalar()!);
        command.CommandText = "SELECT COUNT(*) FROM #PermissionMigrationHistory";
        Assert.Equal(1, (int)command.ExecuteScalar()!);
        command.CommandText = "INSERT INTO #PermissionCatalog (Id, Code, Name, Module, CreatedAt) VALUES (NEWID(), N'products.view', N'Duplicate', N'products', SYSUTCDATETIME())";
        var exception = Assert.Throws<SqlException>(() => command.ExecuteNonQuery());
        Assert.Contains(exception.Number, new[] { 2601, 2627 });
    }

    private static AppDbContext CreateSqlServerContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=MigrationTest;Trusted_Connection=True;TrustServerCertificate=True",
                sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "core"))
            .Options;
        return new AppDbContext(options);
    }
}

public sealed class SqlServerPermissionFactAttribute : FactAttribute
{
    public SqlServerPermissionFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MARKET_TEST_SQLSERVER")))
            Skip = "Set MARKET_TEST_SQLSERVER to run the SQL Server temporary-table integration test.";
    }
}
