using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountTransactionRateSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AmountRub",
                table: "AccountTransactions",
                type: "numeric(28,8)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                table: "AccountTransactions",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsRateApproximate",
                table: "AccountTransactions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "RateAt",
                table: "AccountTransactions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RateToRub",
                table: "AccountTransactions",
                type: "numeric(38,18)",
                nullable: true);

            // Old operations have no historical rates. Capture the available quote
            // once and mark foreign-currency estimates explicitly; keep missing quotes null.
            migrationBuilder.Sql("""
                UPDATE "AccountTransactions" AS t
                SET "CurrencyCode" = a."CurrencyCode",
                    "RateToRub" = CASE
                        WHEN a."CurrencyCode" = 'RUB' THEN 1
                        WHEN c."RateToRub" > 0 AND c."Nominal" > 0
                            THEN NULLIF(round(c."RateToRub" / c."Nominal", 18), 0)
                        ELSE NULL END,
                    "RateAt" = CASE
                        WHEN a."CurrencyCode" <> 'RUB' AND c."RateToRub" > 0 AND c."Nominal" > 0
                            THEN c."RateFetchedAt"
                        ELSE NULL END,
                    "IsRateApproximate" = a."CurrencyCode" <> 'RUB'
                FROM "Accounts" AS a
                JOIN "Currencies" AS c ON c."Code" = a."CurrencyCode"
                WHERE a."Id" = t."AccountId";

                UPDATE "AccountTransactions"
                SET "AmountRub" = round("Amount" * "RateToRub", 8),
                    "RateAt" = CASE WHEN "RateToRub" IS NULL THEN NULL ELSE "RateAt" END;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "CurrencyCode",
                table: "AccountTransactions",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransactions_CurrencyCode",
                table: "AccountTransactions",
                column: "CurrencyCode");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountTransactions_Currencies_CurrencyCode",
                table: "AccountTransactions",
                column: "CurrencyCode",
                principalTable: "Currencies",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AccountTransactions_Currencies_CurrencyCode",
                table: "AccountTransactions");

            migrationBuilder.DropIndex(
                name: "IX_AccountTransactions_CurrencyCode",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "AmountRub",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "IsRateApproximate",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "RateAt",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "RateToRub",
                table: "AccountTransactions");
        }
    }
}
