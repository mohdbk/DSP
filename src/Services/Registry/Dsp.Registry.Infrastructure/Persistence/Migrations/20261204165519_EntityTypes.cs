using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dsp.Registry.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EntityTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {



            migrationBuilder.RenameColumn(
                name: "HolderOrganizationVersion",
                schema: "registry",
                table: "Items",
                newName: "HolderEntityVersion");

            migrationBuilder.AddColumn<string>(
                name: "HolderEntityTypes",
                schema: "registry",
                table: "ItemTypes",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "HolderEntityType",
                schema: "registry",
                table: "Items",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Entities",
                schema: "registry",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TypeCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Identifiers = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IdentityKey = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Profile = table.Column<string>(type: "nvarchar(max)", maxLength: 500, nullable: false),
                    VerificationReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Entities", x => x.Id);
                    table.CheckConstraint("CK_Entities_ProfileIsJson", "ISJSON([Profile]) = 1");
                });

            migrationBuilder.CreateTable(
                name: "EntityTypes",
                schema: "registry",
                columns: table => new
                {
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Identifiers = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ProfileSchema = table.Column<string>(type: "nvarchar(max)", maxLength: 500, nullable: false),
                    ProfileUiSchema = table.Column<string>(type: "nvarchar(max)", maxLength: 500, nullable: false),
                    RequiresVerification = table.Column<bool>(type: "bit", nullable: false),
                    Roles = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityTypes", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "EntityRepresentatives",
                schema: "registry",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RoleCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IsMain = table.Column<bool>(type: "bit", nullable: false),
                    CanManageOthers = table.Column<bool>(type: "bit", nullable: false),
                    AllowedServices = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ValidUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FrozenFrom = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FrozenUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    AddedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AddedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RemovedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityRepresentatives", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EntityRepresentatives_Entities_EntityId",
                        column: x => x.EntityId,
                        principalSchema: "registry",
                        principalTable: "Entities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EntityVersions",
                schema: "registry",
                columns: table => new
                {
                    EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Identifiers = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Profile = table.Column<string>(type: "nvarchar(max)", maxLength: 500, nullable: false),
                    VerificationReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityVersions", x => new { x.EntityId, x.Version });
                    table.ForeignKey(
                        name: "FK_EntityVersions_Entities_EntityId",
                        column: x => x.EntityId,
                        principalSchema: "registry",
                        principalTable: "Entities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Entities_IdentityKey",
                schema: "registry",
                table: "Entities",
                column: "IdentityKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Entities_TypeCode",
                schema: "registry",
                table: "Entities",
                column: "TypeCode");

            migrationBuilder.CreateIndex(
                name: "IX_EntityRepresentatives_EntityId",
                schema: "registry",
                table: "EntityRepresentatives",
                column: "EntityId");

            migrationBuilder.CreateIndex(
                name: "IX_EntityRepresentatives_UserId",
                schema: "registry",
                table: "EntityRepresentatives",
                column: "UserId");

            // ---- Move organisations to entities of type "organization" (the type itself is seeded at startup) ----
            migrationBuilder.Sql("""
                INSERT INTO [registry].[Entities] (Id, TypeCode, Identifiers, IdentityKey, Name, Profile, VerificationReference, Status, Version, CreatedAt, UpdatedAt, UpdatedBy)
                SELECT o.Id, N'organization',
                       (SELECT o.TradeLicenseNumber AS tradeLicenseNumber, o.IssuingAuthority AS issuingAuthority FOR JSON PATH, WITHOUT_ARRAY_WRAPPER),
                       N'organization|' + o.TradeLicenseNumber + N'|' + o.IssuingAuthority,
                       o.Name,
                       COALESCE((SELECT o.LegalForm AS legalForm, JSON_QUERY(o.Activities) AS activities FOR JSON PATH, WITHOUT_ARRAY_WRAPPER), N'{}'),
                       o.NerId, o.Status, o.Version, o.CreatedAt, o.UpdatedAt, o.UpdatedBy
                FROM [registry].[Organizations] o;

                INSERT INTO [registry].[EntityRepresentatives] (Id, EntityId, UserId, Name, RoleCode, IsMain, CanManageOthers, AllowedServices, ValidUntil, FrozenFrom, FrozenUntil, AddedAt, AddedBy, RemovedAt)
                SELECT r.Id, r.OrganizationId, r.UserId, r.Name,
                       CASE r.[Type] WHEN N'Owner' THEN N'owner' WHEN N'AuthorizedSignatory' THEN N'authorized-signatory' ELSE N'delegate' END,
                       r.IsMain, r.CanManageOthers, r.AllowedServices, r.ValidUntil, r.FrozenFrom, r.FrozenUntil, r.AddedAt, r.AddedBy, r.RemovedAt
                FROM [registry].[Representatives] r;

                INSERT INTO [registry].[EntityVersions] (EntityId, Version, Name, Identifiers, Profile, VerificationReference, Status, CreatedAt, CreatedBy)
                SELECT v.OrganizationId, v.Version, v.Name,
                       (SELECT v.TradeLicenseNumber AS tradeLicenseNumber, v.IssuingAuthority AS issuingAuthority FOR JSON PATH, WITHOUT_ARRAY_WRAPPER),
                       COALESCE((SELECT v.LegalForm AS legalForm, JSON_QUERY(v.Activities) AS activities FOR JSON PATH, WITHOUT_ARRAY_WRAPPER), N'{}'),
                       v.NerId, v.Status, v.CreatedAt, v.CreatedBy
                FROM [registry].[OrganizationVersions] v;

                UPDATE [registry].[Items] SET HolderKind = N'Entity', HolderEntityType = N'organization' WHERE HolderKind = N'Organization';
                UPDATE [registry].[ItemTypes] SET Holders = REPLACE(Holders, N'Organization', N'Entity');
                """);

            migrationBuilder.DropTable(
                name: "OrganizationVersions",
                schema: "registry");

            migrationBuilder.DropTable(
                name: "Representatives",
                schema: "registry");

            migrationBuilder.DropTable(
                name: "Organizations",
                schema: "registry");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EntityRepresentatives",
                schema: "registry");

            migrationBuilder.DropTable(
                name: "EntityTypes",
                schema: "registry");

            migrationBuilder.DropTable(
                name: "EntityVersions",
                schema: "registry");

            migrationBuilder.DropTable(
                name: "Entities",
                schema: "registry");

            migrationBuilder.DropColumn(
                name: "HolderEntityTypes",
                schema: "registry",
                table: "ItemTypes");

            migrationBuilder.DropColumn(
                name: "HolderEntityType",
                schema: "registry",
                table: "Items");

            migrationBuilder.RenameColumn(
                name: "HolderEntityVersion",
                schema: "registry",
                table: "Items",
                newName: "HolderOrganizationVersion");

            migrationBuilder.CreateTable(
                name: "Organizations",
                schema: "registry",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Activities = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IssuingAuthority = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    LegalForm = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NerId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TradeLicenseNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Organizations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationVersions",
                schema: "registry",
                columns: table => new
                {
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Activities = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IssuingAuthority = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    LegalForm = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NerId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TradeLicenseNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationVersions", x => new { x.OrganizationId, x.Version });
                    table.ForeignKey(
                        name: "FK_OrganizationVersions_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalSchema: "registry",
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Representatives",
                schema: "registry",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AddedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AllowedServices = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CanManageOthers = table.Column<bool>(type: "bit", nullable: false),
                    FrozenFrom = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FrozenUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsMain = table.Column<bool>(type: "bit", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RemovedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ValidUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Representatives", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Representatives_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalSchema: "registry",
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_TradeLicenseNumber_IssuingAuthority",
                schema: "registry",
                table: "Organizations",
                columns: new[] { "TradeLicenseNumber", "IssuingAuthority" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Representatives_OrganizationId",
                schema: "registry",
                table: "Representatives",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_Representatives_UserId",
                schema: "registry",
                table: "Representatives",
                column: "UserId");
        }
    }
}
