using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Registry.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RepresentativeEmiratesId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                schema: "registry",
                table: "EntityRepresentatives",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AddColumn<string>(
                name: "EmiratesId",
                schema: "registry",
                table: "EntityRepresentatives",
                type: "varchar(15)",
                unicode: false,
                maxLength: 15,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntityRepresentatives_EmiratesId",
                schema: "registry",
                table: "EntityRepresentatives",
                column: "EmiratesId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EntityRepresentatives_EmiratesId",
                schema: "registry",
                table: "EntityRepresentatives");

            migrationBuilder.DropColumn(
                name: "EmiratesId",
                schema: "registry",
                table: "EntityRepresentatives");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                schema: "registry",
                table: "EntityRepresentatives",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);
        }
    }
}
