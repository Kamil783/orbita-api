using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RedesignCalendarEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Legacy rows do not record the event's author, team or time zone.
            // Do not guess these values or silently discard existing events.
            migrationBuilder.Sql("""
                LOCK TABLE "CalendarEvents" IN ACCESS EXCLUSIVE MODE;
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "CalendarEvents") THEN
                        RAISE EXCEPTION 'Cannot migrate non-empty CalendarEvents: legacy events have no reliable author, team or time zone. Prepare an explicit data migration before retrying.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(name: "CalendarEvents");
            migrationBuilder.CreateTable(
                name: "CalendarEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TimeZoneId = table.Column<string>(type: "text", nullable: false),
                    Visibility = table.Column<int>(type: "integer", nullable: false),
                    Color = table.Column<int>(type: "integer", nullable: false),
                    Location = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalendarEvents", x => x.Id);
                    table.CheckConstraint("CK_CalendarEvents_Interval", "\"EndsAtUtc\" > \"StartsAtUtc\"");
                    table.CheckConstraint("CK_CalendarEvents_Version", "\"Version\" > 0");
                    table.CheckConstraint("CK_CalendarEvents_Visibility", "\"Visibility\" IN (1, 2)");
                    table.CheckConstraint("CK_CalendarEvents_Color", "\"Color\" IN (0, 1, 2, 3, 4)");
                    table.CheckConstraint("CK_CalendarEvents_Audit", "\"UpdatedAtUtc\" >= \"CreatedAtUtc\"");
                    table.ForeignKey(
                        name: "FK_CalendarEvents_Teams_TeamId",
                        column: x => x.TeamId, principalTable: "Teams", principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CalendarEvents_AspNetUsers_CreatorId",
                        column: x => x.CreatorId, principalTable: "AspNetUsers", principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.CreateIndex(name: "IX_CalendarEvents_CreatorId", table: "CalendarEvents", column: "CreatorId");
            migrationBuilder.CreateIndex(name: "IX_CalendarEvents_TeamId_StartsAtUtc", table: "CalendarEvents", columns: new[] { "TeamId", "StartsAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "CalendarEvents" IN ACCESS EXCLUSIVE MODE;
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "CalendarEvents") THEN
                        RAISE EXCEPTION 'Cannot roll back non-empty CalendarEvents: the legacy schema cannot preserve new event data. Prepare an explicit data migration before retrying.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(name: "CalendarEvents");
            migrationBuilder.CreateTable(
                name: "CalendarEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    StartTime = table.Column<TimeSpan>(type: "interval", nullable: false),
                    EndTime = table.Column<TimeSpan>(type: "interval", nullable: false),
                    Color = table.Column<int>(type: "integer", nullable: false),
                    Date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Location = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    TaskId = table.Column<Guid>(type: "uuid", nullable: true),
                    GoogleEventId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalendarEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CalendarEvents_TodoItems_TaskId",
                        column: x => x.TaskId, principalTable: "TodoItems", principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });
            migrationBuilder.CreateIndex(name: "IX_CalendarEvents_Date", table: "CalendarEvents", column: "Date");
            migrationBuilder.CreateIndex(name: "IX_CalendarEvents_TaskId", table: "CalendarEvents", column: "TaskId", unique: true);
            migrationBuilder.CreateIndex(name: "IX_CalendarEvents_Type", table: "CalendarEvents", column: "Type");
        }
    }
}
