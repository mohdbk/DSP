using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Workflow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskAssignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "StepId",
                schema: "workflow",
                table: "HumanTasks",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "HumanTaskEvents",
                schema: "workflow",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    By = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    To = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HumanTaskEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HumanTaskEvents_HumanTasks_TaskId",
                        column: x => x.TaskId,
                        principalSchema: "workflow",
                        principalTable: "HumanTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QueueSettings",
                schema: "workflow",
                columns: table => new
                {
                    Queue = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Leaders = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QueueSettings", x => x.Queue);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HumanTasks_ApplicationId_StepId",
                schema: "workflow",
                table: "HumanTasks",
                columns: new[] { "ApplicationId", "StepId" });

            migrationBuilder.CreateIndex(
                name: "IX_HumanTaskEvents_TaskId",
                schema: "workflow",
                table: "HumanTaskEvents",
                column: "TaskId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HumanTaskEvents",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "QueueSettings",
                schema: "workflow");

            migrationBuilder.DropIndex(
                name: "IX_HumanTasks_ApplicationId_StepId",
                schema: "workflow",
                table: "HumanTasks");

            migrationBuilder.DropColumn(
                name: "StepId",
                schema: "workflow",
                table: "HumanTasks");
        }
    }
}
