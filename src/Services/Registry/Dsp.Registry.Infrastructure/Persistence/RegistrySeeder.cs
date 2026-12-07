using Dsp.Registry.Domain.Connectors;
using Dsp.Registry.Domain.Entities;
using Dsp.Platform.Domain.Localization;
using Dsp.Registry.Domain.Items;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Registry.Infrastructure.Persistence;

/// <summary>Development seed: sample item types (organisations, people, and a parent/child pair: licence → branch).</summary>
public static class RegistrySeeder
{
    /// <summary>The entity type existing organisations were migrated to (and the default for companies and establishments).</summary>
    public const string OrganizationType = "organization";

    /// <summary>The hidden catalogue service (and Studio process) that reviews entity registrations.</summary>
    public const string RegistrationServiceCode = "ENTITY-REGISTRATION";

    /// <summary>The development licensing lookup connector.</summary>
    public const string LicensingConnector = "licensing-dev";

    public static EntityType CreateOrganizationType(DateTimeOffset now) => EntityType.Create(
        OrganizationType,
        LocalizedText.Of(("en", "Organisation"), ("ar", "منشأة")),
        LocalizedText.Of(("en", "A company or establishment with a trade licence."), ("ar", "شركة أو مؤسسة لديها رخصة تجارية.")),
        [
            new EntityIdentifier("tradeLicenseNumber", LocalizedText.Of(("en", "Trade licence number"), ("ar", "رقم الرخصة التجارية"))),
            new EntityIdentifier("issuingAuthority", LocalizedText.Of(("en", "Issuing authority"), ("ar", "جهة الإصدار"))),
        ],
        """
        {
          "type": "object",
          "required": ["legalForm", "sector", "established"],
          "properties": {
            "legalForm": { "type": "string", "title": "Legal form", "x-dsp-list": "legal-forms" },
            "sector": { "type": "string", "title": "Sector", "x-dsp-list": "sectors" },
            "established": { "type": "boolean", "title": "Already established (holds a trade licence)" },
            "activities": { "type": "array", "title": "Business activities (ISIC codes)", "items": { "type": "string", "maxLength": 20 }, "maxItems": 50 }
          },
          "if": { "properties": { "established": { "const": true } }, "required": ["established"] },
          "then": { "properties": { "licenceIssueDate": { "type": "string", "format": "date", "title": "Licence issue date" } }, "required": ["licenceIssueDate"] },
          "else": { "properties": { "initialApprovalNumber": { "type": "string", "title": "Initial approval number", "maxLength": 50 } }, "required": ["initialApprovalNumber"] }
        }
        """,
        "{}",
        requiresVerification: true,
        [
            new EntityRole("owner", LocalizedText.Of(("en", "Owner"), ("ar", "المالك")), IsOwner: true, CanManageOthers: true),
            new EntityRole("partner", LocalizedText.Of(("en", "Partner / shareholder"), ("ar", "شريك / مساهم")), CanManageOthers: true, CanSelfRegister: true),
            new EntityRole("authorized-signatory", LocalizedText.Of(("en", "Authorised signatory"), ("ar", "المفوّض بالتوقيع")), CanManageOthers: true, CanSelfRegister: true, MaxAuthorizationMonths: 36),
            new EntityRole("delegate", LocalizedText.Of(("en", "Delegate / third party"), ("ar", "مندوب / طرف ثالث")), CanSelfRegister: true, MaxAuthorizationMonths: 12),
        ],
        "seed",
        now).Value;

    public static async Task SeedAsync(RegistryDbContext db, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        if (!await db.EntityTypes.AnyAsync(t => t.Id == OrganizationType, cancellationToken))
        {
            db.EntityTypes.Add(CreateOrganizationType(now));
            await db.SaveChangesAsync(cancellationToken);
        }

        // The development stand-in for the licensing system (see DevMockLicensingEndpoints).
        if (!await db.LookupConnectors.AnyAsync(c => c.Id == LicensingConnector, cancellationToken))
        {
            db.LookupConnectors.Add(LookupConnector.Create(LicensingConnector,
                LocalizedText.Of(("en", "Licensing system (development)"), ("ar", "نظام الترخيص (تطوير)")),
                "https+http://registry/api/registry/dev/mock-licensing/{issuingAuthority}/{tradeLicenseNumber}",
                null, 10,
                new Dictionary<string, string> { ["en"] = "nameEn", ["ar"] = "nameAr" },
                new Dictionary<string, string>
                {
                    ["legalForm"] = "legalForm", ["sector"] = "sector", ["established"] = "established",
                    ["licenceIssueDate"] = "licence.issueDate", ["activities"] = "activities",
                },
                "seed", now).Value);
            await db.SaveChangesAsync(cancellationToken);
        }

        // While the seed still owns the organisation type, keep it at the current seeded definition: reviewed
        // registration, the licensing lookup and the profile form. An administrator's first edit takes ownership.
        if (await db.EntityTypes.FirstOrDefaultAsync(t => t.Id == OrganizationType, cancellationToken) is { UpdatedBy: "seed" } organization)
        {
            var seeded = CreateOrganizationType(now);
            organization.Update(seeded.Name, seeded.Description, seeded.Identifiers, seeded.ProfileSchema, seeded.ProfileUiSchema, seeded.RequiresVerification, seeded.Roles, "seed", now);
            organization.SetRegistrationService(RegistrationServiceCode, "seed", now);
            organization.SetLookupConnector(LicensingConnector, "seed", now);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.ItemTypes.AnyAsync(t => t.Id == "trade-licence", cancellationToken))
        {
            db.ItemTypes.Add(RegistryItemType.Create("trade-licence", LocalizedText.Of(("en", "Trade licence"), ("ar", "رخصة تجارية")),
                null, "TL", 12, HolderKinds.Entity, "seed", now).Value);
            var branch = RegistryItemType.Create("branch", LocalizedText.Of(("en", "Branch"), ("ar", "فرع")),
                null, "BR", null, HolderKinds.Entity, "seed", now).Value;
            branch.SetParentType("trade-licence", "seed", now);
            db.ItemTypes.Add(branch);
            await db.SaveChangesAsync(cancellationToken);
        }

        // Trade licences: 1 year by default, renewable for up to 3 (only while the seed still owns the type).
        if (await db.ItemTypes.FirstOrDefaultAsync(t => t.Id == "trade-licence", cancellationToken) is { UpdatedBy: "seed" } licence
            && (licence.MaxTermMonths is null || licence.ReminderDays.Count == 0))
        {
            licence.SetMaxTerm(36, "seed", now);
            licence.SetReminders([60, 30, 7], null, null, "seed", now);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (await db.ItemTypes.AnyAsync(t => t.Id == "commercial-agency", cancellationToken))
        {
            return;
        }

        db.ItemTypes.Add(RegistryItemType.Create("commercial-agency", LocalizedText.Of(("en", "Commercial agency registration"), ("ar", "تسجيل وكالة تجارية")),
            null, "AGN", 12, HolderKinds.Entity, "seed", now).Value);
        db.ItemTypes.Add(RegistryItemType.Create("equivalency-certificate", LocalizedText.Of(("en", "Certificate equivalency"), ("ar", "معادلة شهادة")),
            null, "EQV", null, HolderKinds.Person, "seed", now).Value);
        await db.SaveChangesAsync(cancellationToken);
    }
}
