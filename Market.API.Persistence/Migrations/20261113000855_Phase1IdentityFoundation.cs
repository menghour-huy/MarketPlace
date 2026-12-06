using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Market.API.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase1IdentityFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                IF EXISTS (
                    SELECT 1 FROM [AspNetRoles] ar
                    WHERE NOT EXISTS (SELECT 1 FROM [core].[tbl_Roles] tr WHERE tr.[Id] = ar.[Id])
                )
                    THROW 50000, 'Cannot migrate roles: AspNetRoles contains roles missing from core.tbl_Roles.', 1;");

            migrationBuilder.DropForeignKey(
                name: "FK_tbl_RoleClaims_AspNetRoles_RoleId",
                schema: "core",
                table: "tbl_RoleClaims");

            migrationBuilder.DropForeignKey(
                name: "FK_tbl_Roles_AspNetRoles_Id",
                schema: "core",
                table: "tbl_Roles");

            migrationBuilder.DropForeignKey(
                name: "FK_tbl_UserRoles_AspNetRoles_RoleId",
                schema: "core",
                table: "tbl_UserRoles");

            migrationBuilder.AddColumn<string>(
                name: "ConcurrencyStamp",
                schema: "core",
                table: "tbl_Roles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                schema: "core",
                table: "tbl_Roles",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                schema: "core",
                table: "tbl_Roles",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.Sql(@"
                EXEC(N'UPDATE tr
                SET
                    tr.[Name] = ar.[Name],
                    tr.[NormalizedName] = ar.[NormalizedName],
                    tr.[ConcurrencyStamp] = ar.[ConcurrencyStamp]
                FROM [core].[tbl_Roles] tr
                INNER JOIN [AspNetRoles] ar ON ar.[Id] = tr.[Id];');");

            migrationBuilder.DropTable(
                name: "AspNetRoles");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                schema: "core",
                table: "tbl_Roles",
                column: "NormalizedName",
                unique: true,
                filter: "[NormalizedName] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_RoleClaims_tbl_Roles_RoleId",
                schema: "core",
                table: "tbl_RoleClaims",
                column: "RoleId",
                principalSchema: "core",
                principalTable: "tbl_Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_UserRoles_tbl_Roles_RoleId",
                schema: "core",
                table: "tbl_UserRoles",
                column: "RoleId",
                principalSchema: "core",
                principalTable: "tbl_Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_tbl_RoleClaims_tbl_Roles_RoleId",
                schema: "core",
                table: "tbl_RoleClaims");

            migrationBuilder.DropForeignKey(
                name: "FK_tbl_UserRoles_tbl_Roles_RoleId",
                schema: "core",
                table: "tbl_UserRoles");

            migrationBuilder.DropIndex(
                name: "RoleNameIndex",
                schema: "core",
                table: "tbl_Roles");

            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            migrationBuilder.Sql(@"
                INSERT INTO [AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
                SELECT [Id], [Name], [NormalizedName], [ConcurrencyStamp]
                FROM [core].[tbl_Roles];");

            migrationBuilder.DropColumn(
                name: "ConcurrencyStamp",
                schema: "core",
                table: "tbl_Roles");

            migrationBuilder.DropColumn(
                name: "Name",
                schema: "core",
                table: "tbl_Roles");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                schema: "core",
                table: "tbl_Roles");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true,
                filter: "[NormalizedName] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_RoleClaims_AspNetRoles_RoleId",
                schema: "core",
                table: "tbl_RoleClaims",
                column: "RoleId",
                principalTable: "AspNetRoles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_Roles_AspNetRoles_Id",
                schema: "core",
                table: "tbl_Roles",
                column: "Id",
                principalTable: "AspNetRoles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_tbl_UserRoles_AspNetRoles_RoleId",
                schema: "core",
                table: "tbl_UserRoles",
                column: "RoleId",
                principalTable: "AspNetRoles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
