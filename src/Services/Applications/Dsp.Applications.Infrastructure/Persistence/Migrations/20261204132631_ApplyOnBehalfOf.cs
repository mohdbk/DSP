using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Applications.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApplyOnBehalfOf : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OrganizationId",
                schema: "applications",
                table: "Applications",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OrganizationName",
                schema: "applications",
                table: "Applications",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OrganizationVersion",
                schema: "applications",
                table: "Applications",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubjectItemId",
                schema: "applications",
                table: "Applications",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubjectItemNumber",
                schema: "applications",
                table: "Applications",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubjectItemType",
                schema: "applications",
                table: "Applications",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Applications_OrganizationId",
                schema: "applications",
                table: "Applications",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_Applications_SubjectItemId",
                schema: "applications",
                table: "Applications",
                column: "SubjectItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Applications_OrganizationId",
                schema: "applications",
                table: "Applications");

            migrationBuilder.DropIndex(
                name: "IX_Applications_SubjectItemId",
                schema: "applications",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "OrganizationId",
                schema: "applications",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "OrganizationName",
                schema: "applications",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "OrganizationVersion",
                schema: "applications",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "SubjectItemId",
                schema: "applications",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "SubjectItemNumber",
                schema: "applications",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "SubjectItemType",
                schema: "applications",
                table: "Applications");
        }
    }
}
