using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Workflow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CalendarDayHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DayEnd",
                schema: "workflow",
                table: "WorkingCalendars");

            migrationBuilder.DropColumn(
                name: "DayStart",
                schema: "workflow",
                table: "WorkingCalendars");

            migrationBuilder.RenameColumn(
                name: "WorkingDays",
                schema: "workflow",
                table: "WorkingCalendars",
                newName: "WeeklyHours");

            // The old column held a list of day numbers; clear it so the calendar falls back to the default week
            // (WorkingCalendar.EnsureWeek) instead of failing to read it.
            migrationBuilder.Sql("UPDATE [workflow].[WorkingCalendars] SET [WeeklyHours] = N'[]'");

            migrationBuilder.CreateTable(
                name: "SpecialHours",
                schema: "workflow",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: false),
                    Start = table.Column<TimeOnly>(type: "time", nullable: false),
                    End = table.Column<TimeOnly>(type: "time", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CalendarId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecialHours", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SpecialHours_WorkingCalendars_CalendarId",
                        column: x => x.CalendarId,
                        principalSchema: "workflow",
                        principalTable: "WorkingCalendars",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SpecialHours_CalendarId",
                schema: "workflow",
                table: "SpecialHours",
                column: "CalendarId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SpecialHours",
                schema: "workflow");

            migrationBuilder.RenameColumn(
                name: "WeeklyHours",
                schema: "workflow",
                table: "WorkingCalendars",
                newName: "WorkingDays");

            migrationBuilder.AddColumn<TimeOnly>(
                name: "DayEnd",
                schema: "workflow",
                table: "WorkingCalendars",
                type: "time",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.AddColumn<TimeOnly>(
                name: "DayStart",
                schema: "workflow",
                table: "WorkingCalendars",
                type: "time",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));
        }
    }
}
