using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Registry.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RegistryParentItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ParentTypeCode",
                schema: "registry",
                table: "ItemTypes",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ParentItemId",
                schema: "registry",
                table: "Items",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Items_ParentItemId",
                schema: "registry",
                table: "Items",
                column: "ParentItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Items_SourceApplicationId",
                schema: "registry",
                table: "Items",
                column: "SourceApplicationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Items_ParentItemId",
                schema: "registry",
                table: "Items");

            migrationBuilder.DropIndex(
                name: "IX_Items_SourceApplicationId",
                schema: "registry",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "ParentTypeCode",
                schema: "registry",
                table: "ItemTypes");

            migrationBuilder.DropColumn(
                name: "ParentItemId",
                schema: "registry",
                table: "Items");
        }
    }
}
