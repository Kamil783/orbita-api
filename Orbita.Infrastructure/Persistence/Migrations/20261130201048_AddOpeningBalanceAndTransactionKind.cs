using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOpeningBalanceAndTransactionKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "AccountTransactions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpeningBalance",
                table: "Accounts",
                type: "numeric(28,8)",
                nullable: true);

            // Preserve current balances. Historical operations must not be applied again.
            migrationBuilder.Sql("""
                UPDATE "AccountTransactions"
                SET "Kind" = CASE WHEN "Amount" < 0 THEN 1 WHEN "Amount" > 0 THEN 2 ELSE NULL END;

                UPDATE "Accounts" AS a
                SET "OpeningBalance" = a."Balance" - COALESCE(
                    (SELECT SUM(t."Amount") FROM "AccountTransactions" AS t WHERE t."AccountId" = a."Id"),
                    0);
                """);

            migrationBuilder.AlterColumn<int>(
                name: "Kind",
                table: "AccountTransactions",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "OpeningBalance",
                table: "Accounts",
                type: "numeric(28,8)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(28,8)",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_AccountTransactions_Kind_Amount_AccountId",
                table: "AccountTransactions",
                sql: "(\"Kind\" = 1 AND \"Amount\" < 0) OR (\"Kind\" = 2 AND \"Amount\" > 0) OR (\"Kind\" IN (3, 4) AND \"Amount\" <> 0 AND \"AccountId\" IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "AccountTransactions" WHERE "Kind" IN (3, 4)) THEN
                        RAISE EXCEPTION 'Cannot roll back: transfers or adjustments exist and would lose their kind.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_AccountTransactions_Kind_Amount_AccountId",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "OpeningBalance",
                table: "Accounts");
        }
    }
}
