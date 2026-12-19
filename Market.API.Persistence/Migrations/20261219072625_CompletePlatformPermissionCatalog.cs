using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Market.API.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompletePlatformPermissionCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                schema: "core",
                table: "tbl_Permissions",
                columns: new[] { "Id", "Code", "CreatedAt", "Description", "IsActive", "Module", "Name" },
                values: new object[,]
                {
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000105"), "dashboard.view", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "dashboard", "View dashboard" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000106"), "users.create", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "users", "Create users" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000107"), "roles.create", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "roles", "Create roles" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000108"), "roles.update", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "roles", "Update roles" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000109"), "roles.delete", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "roles", "Delete roles" },
                    { new Guid("d802b78f-0c1e-4d90-901f-00000000010a"), "stores.view", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "stores", "View stores" },
                    { new Guid("d802b78f-0c1e-4d90-901f-00000000010b"), "stores.create", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "stores", "Create stores" },
                    { new Guid("d802b78f-0c1e-4d90-901f-00000000010c"), "stores.update", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "stores", "Update stores" },
                    { new Guid("d802b78f-0c1e-4d90-901f-00000000010d"), "stores.delete", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "stores", "Delete stores" },
                    { new Guid("d802b78f-0c1e-4d90-901f-00000000010e"), "products.manage", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "products", "Manage products" },
                    { new Guid("d802b78f-0c1e-4d90-901f-00000000010f"), "orders.manage", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "orders", "Manage orders" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000110"), "support.view", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "support", "View support" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000111"), "support.manage", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "support", "Manage support" },
                    { new Guid("d802b78f-0c1e-4d90-901f-000000000112"), "settings.view", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "settings", "View settings" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Rolling back platform permissions could delete existing grants or store relationships.");
        }
    }
}
