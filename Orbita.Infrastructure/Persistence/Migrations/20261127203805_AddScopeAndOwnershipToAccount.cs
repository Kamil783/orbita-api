using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddScopeAndOwnershipToAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "Accounts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Scope",
                table: "Accounts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Existing accounts are personal and belong to their creators.
            migrationBuilder.Sql("""
                UPDATE "Accounts"
                SET "Scope" = 1,
                    "OwnerUserId" = "CreatorId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_OwnerUserId",
                table: "Accounts",
                column: "OwnerUserId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_Scope_OwnerUserId",
                table: "Accounts",
                sql: "(\"Scope\" = 1 AND \"OwnerUserId\" IS NOT NULL) OR (\"Scope\" = 2 AND \"OwnerUserId\" IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_AspNetUsers_OwnerUserId",
                table: "Accounts",
                column: "OwnerUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_AspNetUsers_OwnerUserId",
                table: "Accounts");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_OwnerUserId",
                table: "Accounts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_Scope_OwnerUserId",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "Scope",
                table: "Accounts");
        }
    }
}
