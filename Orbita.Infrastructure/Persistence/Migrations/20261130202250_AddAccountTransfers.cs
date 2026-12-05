using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AccountTransactions_Accounts_AccountId",
                table: "AccountTransactions");

            migrationBuilder.AddColumn<Guid>(
                name: "TransferGroupId",
                table: "AccountTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountTransactions_TransferGroupId_AccountId",
                table: "AccountTransactions",
                columns: new[] { "TransferGroupId", "AccountId" },
                unique: true,
                filter: "\"TransferGroupId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AccountTransactions_TransferGroup",
                table: "AccountTransactions",
                sql: "(\"Kind\" = 3 AND \"TransferGroupId\" IS NOT NULL AND \"TransferGroupId\" <> '00000000-0000-0000-0000-000000000000' AND \"CategoryId\" IS NULL) OR (\"Kind\" <> 3 AND \"TransferGroupId\" IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountTransactions_Accounts_AccountId",
                table: "AccountTransactions",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // A rollback must not strip the link between the two transfer legs.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "AccountTransactions" WHERE "Kind" = 3) THEN
                        RAISE EXCEPTION 'Cannot roll back: transfer operations exist and would lose their group.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_AccountTransactions_Accounts_AccountId",
                table: "AccountTransactions");

            migrationBuilder.DropIndex(
                name: "IX_AccountTransactions_TransferGroupId_AccountId",
                table: "AccountTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AccountTransactions_TransferGroup",
                table: "AccountTransactions");

            migrationBuilder.DropColumn(
                name: "TransferGroupId",
                table: "AccountTransactions");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountTransactions_Accounts_AccountId",
                table: "AccountTransactions",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
