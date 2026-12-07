using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Workflow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TimersAndSla : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EscalateTo",
                schema: "workflow",
                table: "HumanTasks",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EscalatedAt",
                schema: "workflow",
                table: "HumanTasks",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EscalatedFrom",
                schema: "workflow",
                table: "HumanTasks",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WarnAt",
                schema: "workflow",
                table: "HumanTasks",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WarnedAt",
                schema: "workflow",
                table: "HumanTasks",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Timers",
                schema: "workflow",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowInstanceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StepId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DueAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FiredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancelledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Timers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WorkingCalendars",
                schema: "workflow",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    WorkingDays = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DayStart = table.Column<TimeOnly>(type: "time", nullable: false),
                    DayEnd = table.Column<TimeOnly>(type: "time", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkingCalendars", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Holidays",
                schema: "workflow",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CalendarId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Holidays", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Holidays_WorkingCalendars_CalendarId",
                        column: x => x.CalendarId,
                        principalSchema: "workflow",
                        principalTable: "WorkingCalendars",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HumanTasks_Status_DueAt",
                schema: "workflow",
                table: "HumanTasks",
                columns: new[] { "Status", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Holidays_CalendarId",
                schema: "workflow",
                table: "Holidays",
                column: "CalendarId");

            migrationBuilder.CreateIndex(
                name: "IX_Timers_ApplicationId",
                schema: "workflow",
                table: "Timers",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_Timers_DueAt",
                schema: "workflow",
                table: "Timers",
                column: "DueAt",
                filter: "[FiredAt] IS NULL AND [CancelledAt] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Holidays",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "Timers",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "WorkingCalendars",
                schema: "workflow");

            migrationBuilder.DropIndex(
                name: "IX_HumanTasks_Status_DueAt",
                schema: "workflow",
                table: "HumanTasks");

            migrationBuilder.DropColumn(
                name: "EscalateTo",
                schema: "workflow",
                table: "HumanTasks");

            migrationBuilder.DropColumn(
                name: "EscalatedAt",
                schema: "workflow",
                table: "HumanTasks");

            migrationBuilder.DropColumn(
                name: "EscalatedFrom",
                schema: "workflow",
                table: "HumanTasks");

            migrationBuilder.DropColumn(
                name: "WarnAt",
                schema: "workflow",
                table: "HumanTasks");

            migrationBuilder.DropColumn(
                name: "WarnedAt",
                schema: "workflow",
                table: "HumanTasks");
        }
    }
}
