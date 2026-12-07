using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Registry.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EntityRegistrationService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RegistrationServiceCode",
                schema: "registry",
                table: "EntityTypes",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Entities_VerificationReference",
                schema: "registry",
                table: "Entities",
                column: "VerificationReference");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Entities_VerificationReference",
                schema: "registry",
                table: "Entities");

            migrationBuilder.DropColumn(
                name: "RegistrationServiceCode",
                schema: "registry",
                table: "EntityTypes");
        }
    }
}
