using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Workflow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskListsAndQueueNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Name",
                schema: "workflow",
                table: "QueueSettings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApplicantName",
                schema: "workflow",
                table: "HumanTasks",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SearchText",
                schema: "workflow",
                table: "HumanTasks",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ServiceCode",
                schema: "workflow",
                table: "HumanTasks",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_HumanTasks_ServiceCode",
                schema: "workflow",
                table: "HumanTasks",
                column: "ServiceCode");

            // Existing tasks become searchable by their reference number (new tasks also index the applicant's name).
            migrationBuilder.Sql("UPDATE [workflow].[HumanTasks] SET [SearchText] = LOWER([ReferenceNumber]) WHERE [SearchText] = N''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_HumanTasks_ServiceCode",
                schema: "workflow",
                table: "HumanTasks");

            migrationBuilder.DropColumn(
                name: "Name",
                schema: "workflow",
                table: "QueueSettings");

            migrationBuilder.DropColumn(
                name: "ApplicantName",
                schema: "workflow",
                table: "HumanTasks");

            migrationBuilder.DropColumn(
                name: "SearchText",
                schema: "workflow",
                table: "HumanTasks");

            migrationBuilder.DropColumn(
                name: "ServiceCode",
                schema: "workflow",
                table: "HumanTasks");
        }
    }
}
