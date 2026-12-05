using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveLegacyFinanceTransactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The earlier cutover has moved history into AccountTransactions.
            migrationBuilder.Sql("""
                LOCK TABLE "FinanceTransactions", "ShoppingListItems" IN SHARE ROW EXCLUSIVE MODE;
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "ShoppingListItems" WHERE "FinanceTransactionId" IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM "ShoppingLists" WHERE NOT "UsesAccountLedger") THEN
                        RAISE EXCEPTION 'Migrate all shopping payments to AccountTransactions before removing legacy financial storage.';
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM pg_trigger
                        WHERE tgrelid = '"FinanceTransactions"'::regclass
                            AND tgname = 'TR_FinanceTransactions_ReadOnly' AND tgenabled <> 'D') THEN
                        RAISE EXCEPTION 'Freeze the legacy finance ledger through the cutover migration before cleanup.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_ShoppingListItems_FinanceTransactions_FinanceTransactionId",
                table: "ShoppingListItems");

            migrationBuilder.DropTable(
                name: "FinanceTransactions");

            migrationBuilder.DropIndex(
                name: "IX_ShoppingListItems_FinanceTransactionId",
                table: "ShoppingListItems");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShoppingListItems_SingleLedger",
                table: "ShoppingListItems");

            migrationBuilder.DropColumn(
                name: "FinanceTransactionId",
                table: "ShoppingListItems");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Legacy finance cleanup is irreversible. Restore a consistent database backup instead.");
        }
    }
}
