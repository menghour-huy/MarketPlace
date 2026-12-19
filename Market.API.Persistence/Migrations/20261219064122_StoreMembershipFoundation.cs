using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Market.API.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StoreMembershipFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tbl_Stores",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_Stores", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "tbl_StoreInvitations",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StoreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    InvitedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcceptedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AcceptedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_StoreInvitations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tbl_StoreInvitations_tbl_Stores_StoreId",
                        column: x => x.StoreId,
                        principalSchema: "core",
                        principalTable: "tbl_Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tbl_StoreInvitations_tbl_Users_AcceptedByUserId",
                        column: x => x.AcceptedByUserId,
                        principalSchema: "core",
                        principalTable: "tbl_Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tbl_StoreInvitations_tbl_Users_InvitedByUserId",
                        column: x => x.InvitedByUserId,
                        principalSchema: "core",
                        principalTable: "tbl_Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tbl_StoreMembers",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StoreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    JoinedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_StoreMembers", x => x.Id);
                    table.UniqueConstraint("AK_tbl_StoreMembers_Id_StoreId", x => new { x.Id, x.StoreId });
                    table.ForeignKey(
                        name: "FK_tbl_StoreMembers_tbl_Stores_StoreId",
                        column: x => x.StoreId,
                        principalSchema: "core",
                        principalTable: "tbl_Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tbl_StoreMembers_tbl_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "core",
                        principalTable: "tbl_Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tbl_StoreRoles",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StoreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_StoreRoles", x => x.Id);
                    table.UniqueConstraint("AK_tbl_StoreRoles_Id_StoreId", x => new { x.Id, x.StoreId });
                    table.ForeignKey(
                        name: "FK_tbl_StoreRoles_tbl_Stores_StoreId",
                        column: x => x.StoreId,
                        principalSchema: "core",
                        principalTable: "tbl_Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tbl_StoreMemberRoles",
                schema: "core",
                columns: table => new
                {
                    StoreMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StoreRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StoreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_StoreMemberRoles", x => new { x.StoreMemberId, x.StoreRoleId });
                    table.ForeignKey(
                        name: "FK_tbl_StoreMemberRoles_tbl_StoreMembers_StoreMemberId_StoreId",
                        columns: x => new { x.StoreMemberId, x.StoreId },
                        principalSchema: "core",
                        principalTable: "tbl_StoreMembers",
                        principalColumns: new[] { "Id", "StoreId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_tbl_StoreMemberRoles_tbl_StoreRoles_StoreRoleId_StoreId",
                        columns: x => new { x.StoreRoleId, x.StoreId },
                        principalSchema: "core",
                        principalTable: "tbl_StoreRoles",
                        principalColumns: new[] { "Id", "StoreId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tbl_StoreRolePermissions",
                schema: "core",
                columns: table => new
                {
                    StoreRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tbl_StoreRolePermissions", x => new { x.StoreRoleId, x.PermissionId });
                    table.ForeignKey(
                        name: "FK_tbl_StoreRolePermissions_tbl_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalSchema: "core",
                        principalTable: "tbl_Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tbl_StoreRolePermissions_tbl_StoreRoles_StoreRoleId",
                        column: x => x.StoreRoleId,
                        principalSchema: "core",
                        principalTable: "tbl_StoreRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_StoreInvitations_AcceptedByUserId",
                schema: "core",
                table: "tbl_StoreInvitations",
                column: "AcceptedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_StoreInvitations_InvitedByUserId",
                schema: "core",
                table: "tbl_StoreInvitations",
                column: "InvitedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_StoreInvitations_Status_ExpiresAt",
                schema: "core",
                table: "tbl_StoreInvitations",
                columns: new[] { "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_StoreInvitations_StoreId_Email",
                schema: "core",
                table: "tbl_StoreInvitations",
                columns: new[] { "StoreId", "Email" });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_StoreInvitations_TokenHash",
                schema: "core",
                table: "tbl_StoreInvitations",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tbl_StoreMemberRoles_StoreMemberId_StoreId",
                schema: "core",
                table: "tbl_StoreMemberRoles",
                columns: new[] { "StoreMemberId", "StoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_StoreMemberRoles_StoreRoleId_StoreId",
                schema: "core",
                table: "tbl_StoreMemberRoles",
                columns: new[] { "StoreRoleId", "StoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_tbl_StoreMembers_StoreId_UserId",
                schema: "core",
                table: "tbl_StoreMembers",
                columns: new[] { "StoreId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tbl_StoreMembers_UserId",
                schema: "core",
                table: "tbl_StoreMembers",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_StoreRolePermissions_PermissionId",
                schema: "core",
                table: "tbl_StoreRolePermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "IX_tbl_StoreRoles_StoreId_Name",
                schema: "core",
                table: "tbl_StoreRoles",
                columns: new[] { "StoreId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tbl_StoreInvitations",
                schema: "core");

            migrationBuilder.DropTable(
                name: "tbl_StoreMemberRoles",
                schema: "core");

            migrationBuilder.DropTable(
                name: "tbl_StoreRolePermissions",
                schema: "core");

            migrationBuilder.DropTable(
                name: "tbl_StoreMembers",
                schema: "core");

            migrationBuilder.DropTable(
                name: "tbl_StoreRoles",
                schema: "core");

            migrationBuilder.DropTable(
                name: "tbl_Stores",
                schema: "core");
        }
    }
}
