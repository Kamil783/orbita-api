using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWeeklyRoutineTasks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsRoutine",
                table: "BacklogTasks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "RoutineSourceTaskId",
                table: "BacklogTasks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RoutineSourceWeekId",
                table: "BacklogTasks",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BacklogTasks_RoutineSourceTaskId",
                table: "BacklogTasks",
                column: "RoutineSourceTaskId",
                unique: true,
                filter: "\"RoutineSourceTaskId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BacklogTasks_RoutineSource",
                table: "BacklogTasks",
                sql: "(\"RoutineSourceTaskId\" IS NULL) = (\"RoutineSourceWeekId\" IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BacklogTasks_RoutineSourceTaskId",
                table: "BacklogTasks");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BacklogTasks_RoutineSource",
                table: "BacklogTasks");

            migrationBuilder.DropColumn(
                name: "IsRoutine",
                table: "BacklogTasks");

            migrationBuilder.DropColumn(
                name: "RoutineSourceTaskId",
                table: "BacklogTasks");

            migrationBuilder.DropColumn(
                name: "RoutineSourceWeekId",
                table: "BacklogTasks");
        }
    }
}
