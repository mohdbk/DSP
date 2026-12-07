using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Registry.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecordCertificates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CertificateTemplateCode",
                schema: "registry",
                table: "ItemTypes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CertificateTemplateCode",
                schema: "registry",
                table: "ItemTypes");
        }
    }
}
