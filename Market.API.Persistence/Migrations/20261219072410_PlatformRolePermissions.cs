using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Market.API.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlatformRolePermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "core",
                table: "tbl_Permissions",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "tbl_PlatformPermissionSeeds",
                schema: "core",
                columns: table => new
                {
                    RoleName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    SeededAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_PlatformPermissionSeeds", x => x.RoleName);
                });

            migrationBuilder.CreateTable(
                name: "tbl_RolePermissions",
                schema: "core",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_RolePermissions", x => new { x.RoleId, x.PermissionId });
                    table.ForeignKey(
                        name: "FK_tbl_RolePermissions_tbl_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalSchema: "core",
                        principalTable: "tbl_Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_tbl_RolePermissions_tbl_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "core",
                        principalTable: "tbl_Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "core",
                table: "tbl_Permissions",
                columns: new[] { "Id", "Code", "CreatedAt", "Description", "IsActive", "Module", "Name" },
                values: new object[,]
                {
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000101"), "users.view", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "users", "View users" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000102"), "users.update", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "users", "Update users" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000103"), "users.deactivate", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "users", "Change user status" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000104"), "roles.assign", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "roles", "Assign roles" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_RolePermissions_PermissionId",
                schema: "core",
                table: "tbl_RolePermissions",
                column: "PermissionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Rolling back platform permissions would delete grants or break store permission references.");
        }
    }
}
