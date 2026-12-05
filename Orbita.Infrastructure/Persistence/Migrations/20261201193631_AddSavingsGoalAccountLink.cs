using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSavingsGoalAccountLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AccountId",
                table: "SavingsGoals",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SavingsGoals_AccountId",
                table: "SavingsGoals",
                column: "AccountId",
                unique: true,
                filter: "\"AccountId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SavingsGoals_AccountId_TeamId",
                table: "SavingsGoals",
                columns: new[] { "AccountId", "TeamId" });

            migrationBuilder.AddForeignKey(
                name: "FK_SavingsGoals_Accounts_AccountId_TeamId",
                table: "SavingsGoals",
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
                    IF EXISTS (SELECT 1 FROM "SavingsGoals" WHERE "AccountId" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Cannot roll back: savings goals are account-backed. Revert the finance cutover first.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_SavingsGoals_Accounts_AccountId_TeamId",
                table: "SavingsGoals");

            migrationBuilder.DropIndex(
                name: "IX_SavingsGoals_AccountId",
                table: "SavingsGoals");

            migrationBuilder.DropIndex(
                name: "IX_SavingsGoals_AccountId_TeamId",
                table: "SavingsGoals");

            migrationBuilder.DropColumn(
                name: "AccountId",
                table: "SavingsGoals");
        }
    }
}
