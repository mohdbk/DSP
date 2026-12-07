using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Applications.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProcessStatusLabels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Label",
                schema: "applications",
                table: "ApplicationStatusHistory",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StatusLabel",
                schema: "applications",
                table: "Applications",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Label",
                schema: "applications",
                table: "ApplicationStatusHistory");

            migrationBuilder.DropColumn(
                name: "StatusLabel",
                schema: "applications",
                table: "Applications");
        }
    }
}
