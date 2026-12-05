using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountLifecycleAndPersonalDefaults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CurrentAccountId",
                table: "FinanceBalances",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DefaultAccountId",
                table: "AspNetUsers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IncludeInTotal",
                table: "Accounts",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Accounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "FinanceAccountSources",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    TeamId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinanceAccountSources", x => x.AccountId);
                    table.ForeignKey(
                        name: "FK_FinanceAccountSources_Accounts_AccountId_TeamId",
                        columns: x => new { x.AccountId, x.TeamId },
                        principalTable: "Accounts",
                        principalColumns: new[] { "Id", "TeamId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinanceBalances_CurrentAccountId_TeamId",
                table: "FinanceBalances",
                columns: new[] { "CurrentAccountId", "TeamId" });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_DefaultAccountId_TeamId",
                table: "AspNetUsers",
                columns: new[] { "DefaultAccountId", "TeamId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Users_DefaultAccount_Team",
                table: "AspNetUsers",
                sql: "\"DefaultAccountId\" IS NULL OR \"TeamId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_Archived_ZeroBalance",
                table: "Accounts",
                sql: "NOT \"IsArchived\" OR \"Balance\" = 0");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountSources_AccountId_TeamId",
                table: "FinanceAccountSources",
                columns: new[] { "AccountId", "TeamId" });

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Accounts_DefaultAccountId_TeamId",
                table: "AspNetUsers",
                columns: new[] { "DefaultAccountId", "TeamId" },
                principalTable: "Accounts",
                principalColumns: new[] { "Id", "TeamId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FinanceBalances_Accounts_CurrentAccountId_TeamId",
                table: "FinanceBalances",
                columns: new[] { "CurrentAccountId", "TeamId" },
                principalTable: "Accounts",
                principalColumns: new[] { "Id", "TeamId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                UPDATE "FinanceBalances" b SET "CurrentAccountId" = t."FinanceAccountId"
                FROM "Teams" t WHERE t."Id" = b."TeamId" AND t."FinanceAccountId" IS NOT NULL;

                INSERT INTO "FinanceAccountSources" ("AccountId", "TeamId")
                SELECT "FinanceAccountId", "Id" FROM "Teams" WHERE "FinanceAccountId" IS NOT NULL
                ON CONFLICT ("AccountId") DO NOTHING;

                UPDATE "AspNetUsers" u SET "DefaultAccountId" = (
                    SELECT a."Id" FROM "Accounts" a
                    WHERE a."TeamId" = u."TeamId" AND a."OwnerUserId" = u."Id" AND a."Scope" = 1
                        AND a."CurrencyCode" = 'RUB' AND NOT a."IsArchived" AND a."Balance" % 0.01 = 0
                        AND NOT EXISTS (SELECT 1 FROM "SavingsGoals" g WHERE g."AccountId" = a."Id")
                        AND NOT EXISTS (SELECT 1 FROM "AccountTransactions" tx WHERE tx."AccountId" = a."Id" AND tx."Amount" % 0.01 <> 0)
                    ORDER BY a."CreatedAt", a."Id" LIMIT 1
                ) WHERE u."TeamId" IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Accounts_DefaultAccountId_TeamId",
                table: "AspNetUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_FinanceBalances_Accounts_CurrentAccountId_TeamId",
                table: "FinanceBalances");

            migrationBuilder.DropTable(
                name: "FinanceAccountSources");

            migrationBuilder.DropIndex(
                name: "IX_FinanceBalances_CurrentAccountId_TeamId",
                table: "FinanceBalances");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_DefaultAccountId_TeamId",
                table: "AspNetUsers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Users_DefaultAccount_Team",
                table: "AspNetUsers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_Archived_ZeroBalance",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "CurrentAccountId",
                table: "FinanceBalances");

            migrationBuilder.DropColumn(
                name: "DefaultAccountId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "IncludeInTotal",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Accounts");
        }
    }
}
