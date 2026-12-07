using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Notifications.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DynamicNotificationTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Data migration: the old catch-all "Custom" type becomes the "General" notification type.
            migrationBuilder.Sql("UPDATE [notifications].[Notifications] SET [Type] = N'General' WHERE [Type] = N'Custom' OR [Type] IS NULL OR [Type] = N''");

            migrationBuilder.AlterColumn<string>(
                name: "Type",
                schema: "notifications",
                table: "Notifications",
                type: "nvarchar(41)",
                maxLength: 41,
                nullable: false,
                defaultValue: "General",
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40,
                oldDefaultValue: "Custom");

            migrationBuilder.CreateTable(
                name: "NotificationTypes",
                schema: "notifications",
                columns: table => new
                {
                    Code = table.Column<string>(type: "nvarchar(41)", maxLength: 41, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Icon = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Tone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EmailEnabled = table.Column<bool>(type: "bit", nullable: false),
                    SmsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationTypes", x => x.Code);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_Type",
                schema: "notifications",
                table: "Notifications",
                column: "Type");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NotificationTypes",
                schema: "notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_Type",
                schema: "notifications",
                table: "Notifications");

            migrationBuilder.AlterColumn<string>(
                name: "Type",
                schema: "notifications",
                table: "Notifications",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Custom",
                oldClrType: typeof(string),
                oldType: "nvarchar(41)",
                oldMaxLength: 41,
                oldDefaultValue: "General");
        }
    }
}
