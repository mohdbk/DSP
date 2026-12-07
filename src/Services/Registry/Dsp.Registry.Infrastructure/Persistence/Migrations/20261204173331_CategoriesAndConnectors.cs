using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Registry.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CategoriesAndConnectors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "AllowedServices",
                schema: "registry",
                table: "EntityRepresentatives",
                newName: "AllowedCategories");

            // The old values were service codes, which are not categories. Only development data exists (pre-production),
            // so they are cleared rather than mapped.
            migrationBuilder.Sql("UPDATE [registry].[EntityRepresentatives] SET [AllowedCategories] = N'[]'");

            migrationBuilder.AddColumn<string>(
                name: "LookupConnectorCode",
                schema: "registry",
                table: "EntityTypes",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LookupConnectors",
                schema: "registry",
                columns: table => new
                {
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UrlTemplate = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Headers = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TimeoutSeconds = table.Column<int>(type: "int", nullable: false),
                    NamePaths = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ProfileMapping = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LookupConnectors", x => x.Code);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LookupConnectors",
                schema: "registry");

            migrationBuilder.DropColumn(
                name: "LookupConnectorCode",
                schema: "registry",
                table: "EntityTypes");

            migrationBuilder.RenameColumn(
                name: "AllowedCategories",
                schema: "registry",
                table: "EntityRepresentatives",
                newName: "AllowedServices");
        }
    }
}
