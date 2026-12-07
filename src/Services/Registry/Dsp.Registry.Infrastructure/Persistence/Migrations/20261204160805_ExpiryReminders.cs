using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Registry.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExpiryReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReminderBody",
                schema: "registry",
                table: "ItemTypes",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReminderDays",
                schema: "registry",
                table: "ItemTypes",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]"); // existing types: no reminders (valid JSON)

            migrationBuilder.AddColumn<string>(
                name: "ReminderTitle",
                schema: "registry",
                table: "ItemTypes",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RemindersSent",
                schema: "registry",
                table: "Items",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReminderBody",
                schema: "registry",
                table: "ItemTypes");

            migrationBuilder.DropColumn(
                name: "ReminderDays",
                schema: "registry",
                table: "ItemTypes");

            migrationBuilder.DropColumn(
                name: "ReminderTitle",
                schema: "registry",
                table: "ItemTypes");

            migrationBuilder.DropColumn(
                name: "RemindersSent",
                schema: "registry",
                table: "Items");
        }
    }
}
