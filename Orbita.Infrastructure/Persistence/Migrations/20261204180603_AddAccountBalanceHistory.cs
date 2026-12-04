using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountBalanceHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastMonthClosedAt",
                table: "FinanceBalances");

            migrationBuilder.DropColumn(
                name: "PreviousMonthBalance",
                table: "FinanceBalances");

            migrationBuilder.CreateTable(
                name: "AccountBalanceSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                    CapturedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TotalRub = table.Column<decimal>(type: "numeric", nullable: false),
                    UnvaluedAccountCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountBalanceSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccountBalanceSnapshots_Teams_TeamId",
                        column: x => x.TeamId,
                        principalTable: "Teams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AccountBalanceSnapshotItems",
                columns: table => new
                {
                    SnapshotId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Balance = table.Column<decimal>(type: "numeric(28,8)", nullable: false),
                    RateToRub = table.Column<decimal>(type: "numeric(28,8)", nullable: true),
                    Nominal = table.Column<int>(type: "integer", nullable: false),
                    RateAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    BalanceRub = table.Column<decimal>(type: "numeric", nullable: true),
                    IncludeInTotal = table.Column<bool>(type: "boolean", nullable: false),
                    IsArchived = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountBalanceSnapshotItems", x => new { x.SnapshotId, x.AccountId });
                    table.ForeignKey(
                        name: "FK_AccountBalanceSnapshotItems_AccountBalanceSnapshots_Snapsho~",
                        column: x => x.SnapshotId,
                        principalTable: "AccountBalanceSnapshots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountBalanceSnapshots_TeamId_PeriodStart",
                table: "AccountBalanceSnapshots",
                columns: new[] { "TeamId", "PeriodStart" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Balance history cannot be converted back to a single-account month marker. Restore a consistent backup instead.");
        }
    }
}
