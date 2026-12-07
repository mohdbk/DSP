using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Registry.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RegistryMaxTerm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaxTermMonths",
                schema: "registry",
                table: "ItemTypes",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaxTermMonths",
                schema: "registry",
                table: "ItemTypes");
        }
    }
}
