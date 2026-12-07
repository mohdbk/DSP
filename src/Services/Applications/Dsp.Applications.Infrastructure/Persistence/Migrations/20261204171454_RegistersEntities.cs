using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Applications.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RegistersEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RegistersEntities",
                schema: "applications",
                table: "Applications",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RegistersEntities",
                schema: "applications",
                table: "Applications");
        }
    }
}
