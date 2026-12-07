using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Applications.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StatusReasonsAndCorrectionScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Reasons",
                schema: "applications",
                table: "ApplicationStatusHistory",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CorrectionFields",
                schema: "applications",
                table: "Applications",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "LastReasons",
                schema: "applications",
                table: "Applications",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Reasons",
                schema: "applications",
                table: "ApplicationStatusHistory");

            migrationBuilder.DropColumn(
                name: "CorrectionFields",
                schema: "applications",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "LastReasons",
                schema: "applications",
                table: "Applications");
        }
    }
}
