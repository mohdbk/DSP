using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Documents.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrganizationOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OrganizationId",
                schema: "documents",
                table: "ApplicationOwnerships",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ServiceCode",
                schema: "documents",
                table: "ApplicationOwnerships",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OrganizationId",
                schema: "documents",
                table: "ApplicationOwnerships");

            migrationBuilder.DropColumn(
                name: "ServiceCode",
                schema: "documents",
                table: "ApplicationOwnerships");
        }
    }
}
