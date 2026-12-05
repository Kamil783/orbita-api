using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenTaskBoardAndWeekHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "TodoItems" WHERE "BacklogId" IS NOT NULL GROUP BY "BacklogId" HAVING count(*) > 1) THEN
                        RAISE EXCEPTION 'Review duplicate board cards for the same backlog task before migrating.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "Weeks" WHERE NOT "IsArchived" GROUP BY "TeamId" HAVING count(*) > 1) THEN
                        RAISE EXCEPTION 'Review teams with multiple active weeks before migrating.';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM "TodoItems" t LEFT JOIN "Columns" c ON c."Id" = t."ColumnId"
                        LEFT JOIN "BacklogTasks" b ON b."Id" = t."BacklogId"
                        WHERE c."Id" IS NULL OR (c."TeamId" IS NOT NULL AND c."TeamId" <> t."TeamId")
                           OR (t."BacklogId" IS NOT NULL AND (b."Id" IS NULL OR b."TeamId" <> t."TeamId" OR b."IsArchived"))
                    ) THEN
                        RAISE EXCEPTION 'Review board cards with missing, foreign-team or archived task/column references before migrating.';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM "BacklogTaskWeekEntity" l JOIN "Weeks" w ON w."Id" = l."WeekId"
                        JOIN "BacklogTasks" b ON b."Id" = l."BacklogTaskId" WHERE w."TeamId" <> b."TeamId"
                    ) THEN
                        RAISE EXCEPTION 'Review cross-team task/week links before migrating.';
                    END IF;
                END $$;
                -- The persisted column is authoritative for existing board cards.
                UPDATE "TodoItems" t SET "TaskStatus" = c."Status" FROM "Columns" c WHERE t."ColumnId" = c."Id";
                UPDATE "BacklogTasks" b SET "IsCompleted" = (c."Status" = 3)
                    FROM "TodoItems" t JOIN "Columns" c ON c."Id" = t."ColumnId"
                    WHERE t."BacklogId" = b."Id" AND NOT b."IsArchived";
                UPDATE "BacklogTasks" b SET "InWeek" = EXISTS (SELECT 1 FROM "TodoItems" t WHERE t."BacklogId" = b."Id")
                    WHERE NOT b."IsArchived";
                DELETE FROM "BacklogTaskWeekEntity" l USING "Weeks" w
                    WHERE l."WeekId" = w."Id" AND NOT w."IsArchived"
                      AND NOT EXISTS (SELECT 1 FROM "TodoItems" t WHERE t."BacklogId" = l."BacklogTaskId" AND t."TeamId" = w."TeamId");
                INSERT INTO "BacklogTaskWeekEntity" ("BacklogTaskId", "WeekId")
                    SELECT t."BacklogId", w."Id" FROM "TodoItems" t JOIN "Weeks" w ON w."TeamId" = t."TeamId" AND NOT w."IsArchived"
                    WHERE t."BacklogId" IS NOT NULL ON CONFLICT DO NOTHING;
                WITH ordered AS (
                    SELECT "Id", row_number() OVER (PARTITION BY "TeamId", "ColumnId" ORDER BY "SortOrder", "Id") - 1 AS position
                    FROM "TodoItems"
                ) UPDATE "TodoItems" t SET "SortOrder" = ordered.position FROM ordered WHERE t."Id" = ordered."Id";
                """);
            migrationBuilder.DropIndex(
                name: "IX_Weeks_TeamId",
                table: "Weeks");

            migrationBuilder.AddColumn<bool>(
                name: "HasTaskSnapshot",
                table: "Weeks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "WeekTaskSnapshots",
                columns: table => new
                {
                    WeekId = table.Column<Guid>(type: "uuid", nullable: false),
                    BacklogTaskId = table.Column<Guid>(type: "uuid", nullable: false),
                    Data = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WeekTaskSnapshots", x => new { x.WeekId, x.BacklogTaskId });
                    table.ForeignKey(
                        name: "FK_WeekTaskSnapshots_Weeks_WeekId",
                        column: x => x.WeekId,
                        principalTable: "Weeks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Weeks_OneCurrentPerTeam",
                table: "Weeks",
                column: "TeamId",
                unique: true,
                filter: "NOT \"IsArchived\"");

            migrationBuilder.CreateIndex(
                name: "IX_TodoItems_BacklogId",
                table: "TodoItems",
                column: "BacklogId",
                unique: true,
                filter: "\"BacklogId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Week snapshots and reconciled task states cannot be restored to the old model. Restore a consistent backup instead.");
        }
    }
}
