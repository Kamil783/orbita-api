using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeparateAccountTransactionDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AccountTransactions_AccountId_CreatedAt",
                table: "AccountTransactions");

            migrationBuilder.DropIndex(
                name: "IX_AccountTransactions_TeamId_CreatedAt",
                table: "AccountTransactions");

            migrationBuilder.AddColumn<DateOnly>(
                name: "OccurredOn",
                table: "AccountTransactions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "AccountTransactions",
                type: "timestamp with time zone",
                nullable: true);

            // CreatedAt previously held the editable business date. Its original audit
            // value cannot be recovered; preserve it and derive the date explicitly in UTC.
            migrationBuilder.Sql("""
                UPDATE "AccountTransactions"
                SET "OccurredOn" = ("CreatedAt" AT TIME ZONE 'UTC')::date,
                    "UpdatedAt" = "CreatedAt";
                """);

            migrationBuilder.AlterColumn<DateOnly>(
                name: "OccurredOn",
                table: "AccountTransactions",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "UpdatedAt",
                table: "AccountTransactions",
                type: "timestamp with time zone",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransactions_AccountId_OccurredOn",
                table: "AccountTransactions",
                columns: new[] { "AccountId", "OccurredOn" });

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransactions_TeamId_OccurredOn",
                table: "AccountTransactions",
                columns: new[] { "TeamId", "OccurredOn" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AccountTransactions_AccountId_OccurredOn",
                table: "AccountTransactions");

            migrationBuilder.DropIndex(
                name: "IX_AccountTransactions_TeamId_OccurredOn",
                table: "AccountTransactions");

            // The legacy model reads its business date from CreatedAt.
            migrationBuilder.Sql("""
                UPDATE "AccountTransactions"
                SET "CreatedAt" = ("OccurredOn" + ("CreatedAt" AT TIME ZONE 'UTC')::time) AT TIME ZONE 'UTC';
                """);

            migrationBuilder.DropColumn(
                name: "OccurredOn",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "AccountTransactions");

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransactions_AccountId_CreatedAt",
                table: "AccountTransactions",
                columns: new[] { "AccountId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransactions_TeamId_CreatedAt",
                table: "AccountTransactions",
                columns: new[] { "TeamId", "CreatedAt" });
        }
    }
}
