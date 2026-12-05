using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddShoppingListAccountLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AccountId",
                table: "ShoppingLists",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "UsesAccountLedger",
                table: "ShoppingLists",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "AccountTransactionId",
                table: "ShoppingListItems",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShoppingLists_AccountId_TeamId",
                table: "ShoppingLists",
                columns: new[] { "AccountId", "TeamId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShoppingLists_AccountLedger_Source",
                table: "ShoppingLists",
                sql: "(NOT \"UsesAccountLedger\" AND \"AccountId\" IS NULL) OR (\"UsesAccountLedger\" AND \"IsFromBalance\" = (\"AccountId\" IS NOT NULL))");

            migrationBuilder.CreateIndex(
                name: "IX_ShoppingListItems_AccountTransactionId",
                table: "ShoppingListItems",
                column: "AccountTransactionId",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShoppingListItems_SingleLedger",
                table: "ShoppingListItems",
                sql: "\"FinanceTransactionId\" IS NULL OR \"AccountTransactionId\" IS NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ShoppingListItems_AccountTransactions_AccountTransactionId",
                table: "ShoppingListItems",
                column: "AccountTransactionId",
                principalTable: "AccountTransactions",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ShoppingLists_Accounts_AccountId_TeamId",
                table: "ShoppingLists",
                columns: new[] { "AccountId", "TeamId" },
                principalTable: "Accounts",
                principalColumns: new[] { "Id", "TeamId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "ShoppingLists" WHERE "UsesAccountLedger" OR "AccountId" IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM "ShoppingListItems" WHERE "AccountTransactionId" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Cannot roll back: shopping lists use account payments. Revert the finance cutover first.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_ShoppingListItems_AccountTransactions_AccountTransactionId",
                table: "ShoppingListItems");

            migrationBuilder.DropForeignKey(
                name: "FK_ShoppingLists_Accounts_AccountId_TeamId",
                table: "ShoppingLists");

            migrationBuilder.DropIndex(
                name: "IX_ShoppingLists_AccountId_TeamId",
                table: "ShoppingLists");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShoppingLists_AccountLedger_Source",
                table: "ShoppingLists");

            migrationBuilder.DropIndex(
                name: "IX_ShoppingListItems_AccountTransactionId",
                table: "ShoppingListItems");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShoppingListItems_SingleLedger",
                table: "ShoppingListItems");

            migrationBuilder.DropColumn(
                name: "AccountId",
                table: "ShoppingLists");

            migrationBuilder.DropColumn(
                name: "UsesAccountLedger",
                table: "ShoppingLists");

            migrationBuilder.DropColumn(
                name: "AccountTransactionId",
                table: "ShoppingListItems");
        }
    }
}
