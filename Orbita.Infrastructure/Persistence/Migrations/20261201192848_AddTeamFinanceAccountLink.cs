using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTeamFinanceAccountLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // RUB is the base currency required by the legacy finance bridge.
            migrationBuilder.Sql("""
                INSERT INTO "Currencies" ("Code", "Name", "NumCode", "Kind", "RateToRub", "Nominal", "RateFetchedAt")
                VALUES ('RUB', 'Российский рубль', 643, 0, 1, 1, NULL)
                ON CONFLICT ("Code") DO UPDATE
                SET "NumCode" = 643, "Kind" = 0, "RateToRub" = 1, "Nominal" = 1;
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "FinanceAccountId",
                table: "Teams",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Accounts_Id_TeamId",
                table: "Accounts",
                columns: new[] { "Id", "TeamId" });

            migrationBuilder.CreateIndex(
                name: "IX_Teams_FinanceAccountId",
                table: "Teams",
                column: "FinanceAccountId",
                unique: true,
                filter: "\"FinanceAccountId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Teams_FinanceAccountId_Id",
                table: "Teams",
                columns: new[] { "FinanceAccountId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_Teams_Accounts_FinanceAccountId_Id",
                table: "Teams",
                columns: new[] { "FinanceAccountId", "Id" },
                principalTable: "Accounts",
                principalColumns: new[] { "Id", "TeamId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Do not silently discard a live finance-account binding.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Teams" WHERE "FinanceAccountId" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Cannot roll back: teams are bound to finance accounts. Revert the finance cutover first.';
                    END IF;
                END $$;
                """);

            // Keep RUB: ordinary accounts and transactions may now reference it.
            migrationBuilder.DropForeignKey(
                name: "FK_Teams_Accounts_FinanceAccountId_Id",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_Teams_FinanceAccountId",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_Teams_FinanceAccountId_Id",
                table: "Teams");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Accounts_Id_TeamId",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "FinanceAccountId",
                table: "Teams");
        }
    }
}
