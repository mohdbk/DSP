using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Localization.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CurrencySymbol : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Symbol",
                schema: "localization",
                table: "Currencies",
                type: "nvarchar(4)",
                maxLength: 4,
                nullable: true);

            // The UAE dirham sign (U+20C3) for the seeded AED row of databases created before this column.
            migrationBuilder.Sql("UPDATE [localization].[Currencies] SET [Symbol] = NCHAR(8387) WHERE [Code] = 'AED' AND [Symbol] IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Symbol",
                schema: "localization",
                table: "Currencies");
        }
    }
}
