using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Market.API.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlatformPermissionCacheRevision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE [core].[tbl_PlatformPermissionRevision]
                (
                    [Id] int NOT NULL CONSTRAINT [PK_tbl_PlatformPermissionRevision] PRIMARY KEY,
                    [Version] bigint NOT NULL,
                    CONSTRAINT [CK_tbl_PlatformPermissionRevision_Singleton] CHECK ([Id] = 1)
                );
                INSERT INTO [core].[tbl_PlatformPermissionRevision] ([Id], [Version]) VALUES (1, 0);
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [core].[TR_tbl_RolePermissions_Revision] ON [core].[tbl_RolePermissions]
                AFTER INSERT, UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    UPDATE [core].[tbl_PlatformPermissionRevision] SET [Version] = [Version] + 1 WHERE [Id] = 1;
                    IF @@ROWCOUNT <> 1 THROW 51000, ''Platform permission revision is missing.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [core].[TR_tbl_Permissions_Revision] ON [core].[tbl_Permissions]
                AFTER INSERT, UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    UPDATE [core].[tbl_PlatformPermissionRevision] SET [Version] = [Version] + 1 WHERE [Id] = 1;
                    IF @@ROWCOUNT <> 1 THROW 51000, ''Platform permission revision is missing.'', 1;
                END');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Rolling back permission cache revision would permit stale authorization decisions.");
        }
    }
}
