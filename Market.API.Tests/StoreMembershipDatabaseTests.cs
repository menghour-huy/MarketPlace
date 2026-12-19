using System.Text.RegularExpressions;
using Market.API.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Market.API.Tests;

public class StoreMembershipDatabaseTests
{
    [SqlServerPermissionFact]
    public void Migrations_EnforceMembershipConstraintsAndSeedCatalogOnce()
    {
        var connectionString = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("MARKET_TEST_SQLSERVER"))
        {
            InitialCatalog = "tempdb",
            Pooling = false
        };
        using var connection = new SqlConnection(connectionString.ConnectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        var schema = "test_" + Guid.NewGuid().ToString("N");
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"CREATE SCHEMA [{schema}]";
        command.ExecuteNonQuery();
        command.CommandText = $"CREATE TABLE [{schema}].[tbl_Users] ([Id] uniqueidentifier NOT NULL PRIMARY KEY); CREATE TABLE [{schema}].[__EFMigrationsHistory] ([MigrationId] nvarchar(150) NOT NULL PRIMARY KEY, [ProductVersion] nvarchar(32) NOT NULL);";
        command.ExecuteNonQuery();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString.ConnectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "core"))
            .Options;
        using var db = new AppDbContext(options);
        var script = db.GetService<IMigrator>().GenerateScript(
            "20261219025735_AddRevokedTokens", "20261219064122_StoreMembershipFoundation",
            MigrationsSqlGenerationOptions.Idempotent).Replace("[core].", $"[{schema}].");

        for (var i = 0; i < 2; i++)
        {
            foreach (var batch in Regex.Split(script, @"(?im)^\s*GO\s*$"))
            {
                if (string.IsNullOrWhiteSpace(batch)) continue;
                command.CommandText = batch;
                command.ExecuteNonQuery();
            }
        }

        command.CommandText = $"SELECT COUNT(*) FROM [{schema}].[tbl_Permissions]";
        Assert.Equal(12, (int)command.ExecuteScalar()!);
        command.CommandText = $"SELECT COUNT(*) FROM [{schema}].[__EFMigrationsHistory]";
        Assert.Equal(2, (int)command.ExecuteScalar()!);

        var storeA = Guid.NewGuid();
        var storeB = Guid.NewGuid();
        var user = Guid.NewGuid();
        var memberA = Guid.NewGuid();
        var memberB = Guid.NewGuid();
        var roleA = Guid.NewGuid();
        var roleB = Guid.NewGuid();
        var permission = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000001");
        command.Parameters.AddWithValue("@storeA", storeA);
        command.Parameters.AddWithValue("@storeB", storeB);
        command.Parameters.AddWithValue("@user", user);
        command.Parameters.AddWithValue("@memberA", memberA);
        command.Parameters.AddWithValue("@memberB", memberB);
        command.Parameters.AddWithValue("@roleA", roleA);
        command.Parameters.AddWithValue("@roleB", roleB);
        command.Parameters.AddWithValue("@permission", permission);
        command.CommandText = $@"
INSERT INTO [{schema}].[tbl_Stores] (Id) VALUES (@storeA), (@storeB);
INSERT INTO [{schema}].[tbl_Users] (Id) VALUES (@user);
INSERT INTO [{schema}].[tbl_StoreMembers] (Id, StoreId, UserId, Status, JoinedAt, CreatedAt)
VALUES (@memberA, @storeA, @user, 'Active', SYSUTCDATETIME(), SYSUTCDATETIME()),
       (@memberB, @storeB, @user, 'Active', SYSUTCDATETIME(), SYSUTCDATETIME());
INSERT INTO [{schema}].[tbl_StoreRoles] (Id, StoreId, Name, IsSystem, IsActive, CreatedAt)
VALUES (@roleA, @storeA, 'Manager', 0, 1, SYSUTCDATETIME()),
       (@roleB, @storeB, 'Manager', 0, 1, SYSUTCDATETIME());
INSERT INTO [{schema}].[tbl_StoreMemberRoles] (StoreMemberId, StoreRoleId, StoreId) VALUES (@memberA, @roleA, @storeA);
INSERT INTO [{schema}].[tbl_StoreRolePermissions] (StoreRoleId, PermissionId) VALUES (@roleA, @permission);
INSERT INTO [{schema}].[tbl_StoreInvitations] (Id, StoreId, Email, TokenHash, Status, ExpiresAt, InvitedByUserId, CreatedAt)
VALUES (NEWID(), @storeA, 'staff@example.test', 'hashed-token', 'Pending', DATEADD(day, 1, SYSUTCDATETIME()), @user, SYSUTCDATETIME());";
        command.ExecuteNonQuery();

        AssertSqlFailure(command, $"INSERT INTO [{schema}].[tbl_StoreMembers] (Id, StoreId, UserId, Status, JoinedAt, CreatedAt) VALUES (NEWID(), @storeA, @user, 'Active', SYSUTCDATETIME(), SYSUTCDATETIME())", 2601, 2627);
        AssertSqlFailure(command, $"INSERT INTO [{schema}].[tbl_StoreRoles] (Id, StoreId, Name, IsSystem, IsActive, CreatedAt) VALUES (NEWID(), @storeA, 'Manager', 0, 1, SYSUTCDATETIME())", 2601, 2627);
        AssertSqlFailure(command, $"INSERT INTO [{schema}].[tbl_Permissions] (Id, Code, Name, Module, CreatedAt) VALUES (NEWID(), 'products.view', 'Duplicate', 'products', SYSUTCDATETIME())", 2601, 2627);
        AssertSqlFailure(command, $"INSERT INTO [{schema}].[tbl_StoreMemberRoles] (StoreMemberId, StoreRoleId, StoreId) VALUES (@memberA, @roleA, @storeA)", 2601, 2627);
        AssertSqlFailure(command, $"INSERT INTO [{schema}].[tbl_StoreRolePermissions] (StoreRoleId, PermissionId) VALUES (@roleA, @permission)", 2601, 2627);
        AssertSqlFailure(command, $"INSERT INTO [{schema}].[tbl_StoreMemberRoles] (StoreMemberId, StoreRoleId, StoreId) VALUES (@memberA, @roleB, @storeA)", 547);
        AssertSqlFailure(command, $"INSERT INTO [{schema}].[tbl_StoreMemberRoles] (StoreMemberId, StoreRoleId, StoreId) VALUES (@memberA, @roleB, @storeB)", 547);
        AssertSqlFailure(command, $"UPDATE [{schema}].[tbl_StoreMemberRoles] SET StoreRoleId = @roleB WHERE StoreMemberId = @memberA", 547);
        AssertSqlFailure(command, $"INSERT INTO [{schema}].[tbl_StoreInvitations] (Id, StoreId, Email, TokenHash, Status, ExpiresAt, InvitedByUserId, CreatedAt) VALUES (NEWID(), @storeA, 'staff@example.test', 'hashed-token', 'Pending', SYSUTCDATETIME(), @user, SYSUTCDATETIME())", 2601, 2627);
        AssertSqlFailure(command, $"INSERT INTO [{schema}].[tbl_StoreInvitations] (Id, StoreId, Email, TokenHash, Status, ExpiresAt, InvitedByUserId, CreatedAt) VALUES (NEWID(), @storeA, 'staff@example.test', 'another-hash', 'Pending', SYSUTCDATETIME(), NEWID(), SYSUTCDATETIME())", 547);
        AssertSqlFailure(command, $"DELETE FROM [{schema}].[tbl_Stores] WHERE Id = @storeA", 547);
        AssertSqlFailure(command, $"DELETE FROM [{schema}].[tbl_Users] WHERE Id = @user", 547);
        transaction.Rollback();
    }

    private static void AssertSqlFailure(SqlCommand command, string sql, params int[] expectedNumbers)
    {
        command.CommandText = sql;
        var exception = Assert.Throws<SqlException>(() => command.ExecuteNonQuery());
        Assert.Contains(exception.Number, expectedNumbers);
    }
}
