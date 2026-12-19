using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Market.API.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PermissionCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tbl_Permissions",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Module = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_Permissions", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "core",
                table: "tbl_Permissions",
                columns: new[] { "Id", "Code", "CreatedAt", "Description", "Module", "Name" },
                values: new object[,]
                {
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000001"), "products.view", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "products", "View products" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000002"), "products.create", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "products", "Create products" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000003"), "products.update", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "products", "Update products" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000004"), "products.delete", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "products", "Delete products" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000005"), "orders.view", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "orders", "View orders" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000006"), "orders.update", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "orders", "Update orders" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000007"), "staff.view", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "staff", "View staff" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000008"), "staff.invite", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "staff", "Invite staff" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000009"), "staff.manage", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "staff", "Manage staff" },
                    { new Guid("d802b78f-0c1e-4d90-901f-00000000000a"), "roles.view", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "roles", "View roles" },
                    { new Guid("d802b78f-0c1e-4d90-901f-00000000000b"), "roles.manage", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "roles", "Manage roles" },
                    { new Guid("d802b78f-0c1e-4d90-901f-00000000000c"), "settings.manage", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "settings", "Manage settings" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_Permissions_Code",
                schema: "core",
                table: "tbl_Permissions",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tbl_Permissions",
                schema: "core");
        }
    }
}
