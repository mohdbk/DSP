using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HiddenServices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsHidden",
                schema: "catalog",
                table: "Services",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsHidden",
                schema: "catalog",
                table: "Services");
        }
    }
}
