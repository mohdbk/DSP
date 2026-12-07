using Dsp.Platform.Domain.Localization;
using Dsp.Registry.Domain.Items;
using Dsp.Registry.Domain.Connectors;
using Dsp.Registry.Domain.Entities;

namespace Dsp.Registry.Domain.Tests;

public class EntityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);
    private static LocalizedText L(string en) => LocalizedText.Of(("en", en), ("ar", en));

    internal static EntityType OrganizationType(bool requiresVerification = true) => EntityType.Create(
        "organization", L("Organisation"), null,
        [new EntityIdentifier("tradeLicenseNumber", L("Trade licence")), new EntityIdentifier("issuingAuthority", L("Authority"))],
        """{"type":"object","properties":{"legalForm":{"type":"string"}}}""", null, requiresVerification,
        [new EntityRole("owner", L("Owner"), IsOwner: true), new EntityRole("authorized-signatory", L("Signatory"), CanManageOthers: true), new EntityRole("delegate", L("Delegate"))],
        "admin", Now).Value;

    private static Person P(string userId) => Person.Of(userId, null);

    private const string SaraId = "784-1990-1234567-1";

    private static Dictionary<string, string> Ids(string licence = "cn-123", string authority = "ded-dxb") =>
        new() { ["tradeLicenseNumber"] = licence, ["issuingAuthority"] = authority };

    private static RegistryEntity Active(EntityType? type = null)
    {
        var entity = RegistryEntity.Register(type ?? OrganizationType(), Ids(), L("Acme Trading"), """{"legalForm":"LLC"}""", P("owner-1"), L("Owner"), Now).Value;
        if (entity.Status == EntityStatus.PendingVerification)
        {
            Assert.True(entity.Verify("NER-9", "staff", Now).IsSuccess);
        }

        return entity;
    }

    [Fact]
    public void Register_normalises_identifiers_makes_the_citizen_the_main_owner_and_snapshots_version_1()
    {
        var type = OrganizationType();
        var entity = RegistryEntity.Register(type, Ids(), L("Acme"), null, P("owner-1"), L("Owner"), Now).Value;

        Assert.Equal("CN-123", entity.Identifiers["tradeLicenseNumber"]);
        Assert.Equal("organization|CN-123|DED-DXB", entity.IdentityKey);
        Assert.Equal(EntityStatus.PendingVerification, entity.Status);
        var owner = Assert.Single(entity.Representatives);
        Assert.True(owner is { IsMain: true, CanManageOthers: true, RoleCode: "owner" });
        Assert.Equal(1, entity.Version);
        Assert.Single(entity.Snapshots);
        Assert.Equal("Registry.InvalidIdentifiers", RegistryEntity.Register(type, new Dictionary<string, string> { ["tradeLicenseNumber"] = "x" }, L("A"), null, P("o"), L("O"), Now).Error.Code);
    }

    [Fact]
    public void Types_without_verification_are_usable_at_once()
    {
        var entity = RegistryEntity.Register(OrganizationType(requiresVerification: false), Ids(), L("Family"), null, P("owner-1"), L("Owner"), Now).Value;
        Assert.Equal(EntityStatus.Active, entity.Status);
        Assert.True(entity.CanAct(P("owner-1"), null, Now));
    }

    [Fact]
    public void Nobody_can_act_until_a_verified_type_is_verified()
    {
        var entity = RegistryEntity.Register(OrganizationType(), Ids(), L("Acme"), null, P("owner-1"), L("Owner"), Now).Value;
        Assert.False(entity.CanAct(P("owner-1"), null, Now));
        Assert.True(entity.CanManage(P("owner-1"), Now));

        entity.Verify("NER-1", "staff", Now);
        Assert.True(entity.CanAct(P("owner-1"), null, Now));
        Assert.Equal("NER-1", entity.VerificationReference);
        Assert.Equal(2, entity.Version);
    }

    [Fact]
    public void Representatives_take_a_role_of_the_type_and_are_limited_by_services_expiry_and_freeze()
    {
        var type = OrganizationType();
        var entity = Active(type);
        Assert.Equal("Registry.Invalid", entity.AddRepresentative(type, P("x"), L("X"), "chairman", false, null, null, "owner-1", Now).Error.Code);

        var pro = entity.AddRepresentative(type, P("pro-1"), L("PRO"), "delegate", false, ["AGENCY-RENEW"], Now.AddDays(30), "owner-1", Now).Value;
        Assert.True(entity.CanAct(P("pro-1"), "AGENCY-RENEW", Now));
        Assert.False(entity.CanAct(P("pro-1"), "AGENCY-CANCEL", Now));
        Assert.False(entity.CanManage(P("pro-1"), Now));
        Assert.False(entity.CanAct(P("pro-1"), "AGENCY-RENEW", Now.AddDays(31)));

        entity.FreezeRepresentative(pro.Id, Now.AddDays(1), Now.AddDays(5), "owner-1", Now);
        Assert.False(entity.CanAct(P("pro-1"), "AGENCY-RENEW", Now.AddDays(2)));
        Assert.True(entity.CanAct(P("pro-1"), "AGENCY-RENEW", Now.AddDays(6)));

        var signatory = entity.AddRepresentative(type, P("sig-1"), L("Sig"), "authorized-signatory", false, null, null, "owner-1", Now).Value;
        Assert.True(signatory.CanManageOthers); // the role grants it
    }

    [Fact]
    public void Suspended_entities_cannot_be_acted_for()
    {
        var entity = Active();
        entity.ChangeStatus(EntityStatus.Suspended, "staff", Now);
        Assert.False(entity.CanAct(P("owner-1"), null, Now));
    }

    [Fact]
    public void Representatives_are_unique_and_the_main_one_cannot_be_removed()
    {
        var type = OrganizationType();
        var entity = Active(type);
        entity.AddRepresentative(type, P("rep-1"), L("Rep"), "authorized-signatory", true, null, null, "owner-1", Now);

        Assert.Equal("Registry.AlreadyRepresentative", entity.AddRepresentative(type, P("rep-1"), L("Rep"), "delegate", false, null, null, "owner-1", Now).Error.Code);
        var main = entity.Representatives.Single(r => r.IsMain);
        Assert.Equal("Registry.MainRepresentative", entity.RemoveRepresentative(main.Id, "owner-1", Now).Error.Code);

        var rep = entity.Representatives.Single(r => r.UserId == "rep-1");
        Assert.True(entity.RemoveRepresentative(rep.Id, "owner-1", Now).IsSuccess);
        Assert.False(entity.CanAct(P("rep-1"), null, Now));
    }

    [Theory]
    [InlineData("784-1990-1234567-1", "784199012345671")]
    [InlineData("784 1990 1234567 1", "784199012345671")]
    [InlineData("784199012345671", "784199012345671")]
    [InlineData("123-1990-1234567-1", null)]
    [InlineData("784-1990-123", null)]
    [InlineData("", null)]
    public void Emirates_ids_are_normalised_to_15_digits(string input, string? expected) =>
        Assert.Equal(expected, Person.NormalizeEmiratesId(input));

    [Fact]
    public void A_person_added_by_emirates_id_is_recognised_when_they_sign_in()
    {
        var type = OrganizationType();
        var entity = Active(type);
        Assert.Equal("Registry.Invalid", entity.AddRepresentative(type, Person.ByEmiratesId("12345"), L("X"), "delegate", false, null, null, "owner-1", Now).Error.Code);
        Assert.True(entity.AddRepresentative(type, Person.ByEmiratesId(SaraId), L("Sara"), "delegate", false, null, null, "owner-1", Now).IsSuccess);

        var sara = Person.Of("uaepass-sara", "784199012345671"); // her UAE PASS token carries the ID
        Assert.True(entity.CanAct(sara, null, Now));
        Assert.False(entity.CanAct(Person.Of("uaepass-other", "784199099999991"), null, Now));
        Assert.Equal("Registry.AlreadyRepresentative", entity.AddRepresentative(type, Person.ByEmiratesId("784199012345671"), L("Sara"), "delegate", false, null, null, "owner-1", Now).Error.Code);
        Assert.True(entity.RemoveRepresentative(Person.ByEmiratesId(SaraId), "owner-1", Now).IsSuccess);
        Assert.False(entity.CanAct(sara, null, Now));
    }

    [Fact]
    public void Ownership_moves_to_a_new_person_and_the_previous_owner_keeps_the_chosen_role()
    {
        var type = OrganizationType();
        var entity = Active(type);
        var previous = entity.MainRepresentative!;

        Assert.Equal("Registry.Invalid", entity.TransferOwnership(type, Person.ByEmiratesId(SaraId), L("Sara"), "owner", "owner-1", Now).Error.Code);
        Assert.Equal("Registry.Invalid", entity.TransferOwnership(type, Person.ByEmiratesId(SaraId), L("Sara"), "chairman", "owner-1", Now).Error.Code);
        Assert.True(entity.TransferOwnership(type, Person.ByEmiratesId(SaraId), L("Sara"), "authorized-signatory", "owner-1", Now).IsSuccess);

        var owner = entity.MainRepresentative!;
        Assert.Equal("784199012345671", owner.EmiratesId);
        Assert.True(owner is { RoleCode: "owner", CanManageOthers: true, AllowedCategories.Count: 0, ValidUntil: null });
        Assert.True(previous is { IsMain: false, RoleCode: "authorized-signatory", RemovedAt: null });
        Assert.True(entity.CanManage(P("owner-1"), Now));                      // a signatory still manages
        Assert.Equal("Registry.AlreadyOwner", entity.TransferOwnership(type, Person.ByEmiratesId(SaraId), L("Sara"), null, "owner-1", Now).Error.Code);
        Assert.Single(entity.Representatives, r => r.IsMain);
        Assert.Contains(entity.DomainEvents, e => e is OwnershipTransferredDomainEvent);
    }

    [Fact]
    public void Signed_in_people_complete_their_links_and_duplicates_are_merged()
    {
        var type = OrganizationType();
        var entity = Active(type);                                   // owner-1 linked by UAE PASS account only
        entity.AddRepresentative(type, Person.ByEmiratesId(SaraId), L("Sara"), "delegate", false, null, null, "owner-1", Now);
        var owner = Person.Of("owner-1", "784198811111111");

        Assert.True(entity.Recognise(owner, Now));
        Assert.Equal("784198811111111", entity.MainRepresentative!.EmiratesId);
        Assert.False(entity.Recognise(owner, Now));                 // nothing left to learn

        Assert.True(entity.Recognise(Person.Of("uaepass-sara", SaraId), Now));
        Assert.Equal("uaepass-sara", entity.Representatives.Single(r => r.EmiratesId == "784199012345671").UserId);

        // A transfer by Emirates ID to someone whose old link had no ID creates a second link; recognising them merges it.
        var legacy = Active(type);
        Assert.True(legacy.TransferOwnership(type, Person.ByEmiratesId("784198811111111"), L("Owner"), "delegate", "owner-1", Now).IsSuccess);
        Assert.Equal(2, legacy.ActiveRepresentatives(Now).Count(r => r.Matches(owner)));
        Assert.True(legacy.Recognise(owner, Now));
        var kept = Assert.Single(legacy.ActiveRepresentatives(Now), r => r.Matches(owner));
        Assert.True(kept is { IsMain: true, UserId: "owner-1", EmiratesId: "784198811111111" });
        Assert.Equal("Owner", kept.Name.Get("en"));                // the transfer gave a name; the merge keeps one either way
        var unnamed = Active(type);
        unnamed.TransferOwnership(type, Person.ByEmiratesId("784198811111111"), LocalizedText.Empty, "delegate", "owner-1", Now);
        unnamed.Recognise(owner, Now);
        Assert.Equal("Owner", unnamed.MainRepresentative!.Name.Get("en")); // taken from the merged link
    }

    [Fact]
    public void Ownership_can_go_to_a_current_representative_and_the_previous_owner_can_leave()
    {
        var type = OrganizationType();
        var entity = Active(type);
        entity.AddRepresentative(type, P("pro-1"), L("PRO"), "delegate", false, ["trademarks"], Now.AddDays(30), "owner-1", Now);

        Assert.True(entity.TransferOwnership(type, P("pro-1"), L("PRO"), null, "owner-1", Now).IsSuccess);

        var pro = entity.MainRepresentative!;
        Assert.True(pro is { UserId: "pro-1", RoleCode: "owner", CanManageOthers: true, AllowedCategories.Count: 0, ValidUntil: null });
        Assert.True(entity.CanAct(P("pro-1"), "auditing-accounts", Now.AddDays(60))); // limits lifted
        Assert.False(entity.CanAct(P("owner-1"), null, Now));                         // the previous owner left
        Assert.Equal(2, entity.Representatives.Count);
    }

    [Fact]
    public void Profile_changes_create_a_new_version()
    {
        var entity = Active();
        entity.UpdateProfile(L("Acme Holding"), """{"legalForm":"PJSC"}""", "owner-1", Now);

        Assert.Equal(3, entity.Version);
        Assert.Equal("Acme Holding", entity.Snapshots.Single(s => s.Version == 3).Name.Get("en"));
        Assert.Contains("PJSC", entity.Snapshots.Single(s => s.Version == 3).Profile);
        Assert.Equal("Acme Trading", entity.Snapshots.Single(s => s.Version == 2).Name.Get("en"));
    }

    [Fact]
    public void Registrants_choose_a_self_registrable_role_within_its_authorisation_limit()
    {
        var type = EntityType.Create("organization", L("Organisation"), null, [new EntityIdentifier("number", L("No"))], null, null, true,
            [new EntityRole("owner", L("Owner"), IsOwner: true), new EntityRole("signatory", L("Signatory"), CanSelfRegister: true, MaxAuthorizationMonths: 12),
             new EntityRole("auditor", L("Auditor"))], "admin", Now).Value;

        Assert.Equal("owner", type.CheckRegistrantRole(null, null, Now).Value.Code);                         // default
        Assert.True(type.CheckRegistrantRole("auditor", null, Now).IsFailure);                                // not self-registrable
        Assert.True(type.CheckRegistrantRole("signatory", null, Now).IsFailure);                              // needs an end date
        Assert.True(type.CheckRegistrantRole("signatory", Now.AddMonths(13), Now).IsFailure);                 // too long
        var signatory = type.CheckRegistrantRole("signatory", Now.AddMonths(6), Now).Value;

        var reviewed = RegistryEntity.Register(type, new Dictionary<string, string> { ["number"] = "77" }, L("Acme"), null, P("sig-1"), L("Sig"), Now,
            signatory, Now.AddMonths(6), ["TRADEMARKS"], verificationReference: "DSP-2026-000123").Value;
        Assert.Equal(EntityStatus.Active, reviewed.Status);                                                    // the review replaced verification
        Assert.Equal("DSP-2026-000123", reviewed.VerificationReference);
        var main = Assert.Single(reviewed.Representatives);
        Assert.True(main is { IsMain: true, RoleCode: "signatory", CanManageOthers: true });
        Assert.Equal(Now.AddMonths(6), main.ValidUntil);
        Assert.False(reviewed.CanAct(P("sig-1"), null, Now.AddMonths(7)));                                        // the authorisation ended
    }

    [Fact]
    public void Representatives_are_authorised_per_service_category()
    {
        var type = OrganizationType();
        var entity = Active(type);
        entity.AddRepresentative(type, P("pro-1"), L("PRO"), "delegate", false, ["trademarks", "commercial-agencies"], null, "owner-1", Now);

        Assert.True(entity.CanAct(P("pro-1"), "trademarks", Now));
        Assert.True(entity.CanAct(P("pro-1"), "COMMERCIAL-AGENCIES", Now));
        Assert.False(entity.CanAct(P("pro-1"), "auditing-accounts", Now));
        Assert.False(entity.CanAct(P("pro-1"), "unknown:SOME-SERVICE", Now)); // a service the catalogue does not know
        Assert.True(entity.CanAct(P("owner-1"), "auditing-accounts", Now));   // no restriction = every category
    }

    [Fact]
    public void Lookup_connectors_fill_and_escape_identifiers_and_validate_their_settings()
    {
        var connector = LookupConnector.Create("licensing", L("Licensing"), "https://licensing.example/api/{issuingAuthority}/{tradeLicenseNumber}",
            new Dictionary<string, string> { ["X-Api-Key"] = "{secret:Connectors:Licensing:ApiKey}" }, 10,
            new Dictionary<string, string> { ["en"] = "nameEn" }, new Dictionary<string, string> { ["licenceIssueDate"] = "licence.issueDate" }, "admin", Now).Value;

        Assert.Equal("https://licensing.example/api/DED/CN%2F12%2034", connector.BuildUrl(new Dictionary<string, string> { ["issuingAuthority"] = "DED", ["tradeLicenseNumber"] = "CN/12 34" }));
        Assert.Null(connector.BuildUrl(new Dictionary<string, string> { ["issuingAuthority"] = "DED" }));

        Assert.True(LookupConnector.Create("bad code", L("x"), "https://a.example/{x}", null, 10, null, null, "a", Now).IsFailure);
        Assert.True(LookupConnector.Create("ftp", L("x"), "ftp://a.example/{x}", null, 10, null, null, "a", Now).IsFailure);
        Assert.True(LookupConnector.Create("slow", L("x"), "https://a.example/{x}", null, 120, null, null, "a", Now).IsFailure);
        Assert.True(LookupConnector.Create("paths", L("x"), "https://a.example/{x}", null, 10, null, new Dictionary<string, string> { ["f"] = "a..b" }, "a", Now).IsFailure);
        Assert.True(LookupConnector.Create("discovery", L("x"), "https+http://registry/api/{x}", null, 10, null, null, "a", Now).IsSuccess);
    }

    [Fact]
    public void Entity_types_are_validated()
    {
        LocalizedText n = L("X");
        EntityIdentifier[] id = [new("number", n)];
        EntityRole[] owner = [new("owner", n, IsOwner: true)];
        Assert.True(EntityType.Create("Bad Code", n, null, id, null, null, false, owner, "a", Now).IsFailure);
        Assert.True(EntityType.Create("family-file", n, null, [], null, null, false, owner, "a", Now).IsFailure);                   // no identifiers
        Assert.True(EntityType.Create("family-file", n, null, [new("Number", n)], null, null, false, owner, "a", Now).IsFailure);   // key not camelCase
        Assert.True(EntityType.Create("family-file", n, null, [new("number", n, "([")], null, null, false, owner, "a", Now).IsFailure); // bad pattern
        Assert.True(EntityType.Create("family-file", n, null, id, null, null, false, [new("member", n)], "a", Now).IsFailure);     // no owner role
        Assert.True(EntityType.Create("family-file", n, null, id, "[1]", null, false, owner, "a", Now).IsFailure);                 // schema not an object

        var family = EntityType.Create("family-file", L("Family file"), null, [new("familyBookNumber", n, "^[0-9]{6}$")], null, null, false, owner, "a", Now).Value;
        Assert.True(family.OwnerRole.CanManageOthers);
        Assert.Equal("Registry.InvalidIdentifiers", family.NormalizeIdentifiers(new Dictionary<string, string> { ["familyBookNumber"] = "12ab" }).Error.Code);
        Assert.True(family.NormalizeIdentifiers(new Dictionary<string, string> { ["familyBookNumber"] = " 123456 " }).IsSuccess);
    }
}

public class RegistryItemTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);
    private static LocalizedText L(string en) => LocalizedText.Of(("en", en), ("ar", en));

    private static RegistryItemType Agency() => RegistryItemType.Create("commercial-agency", L("Agency"), null, "AGN", 12, HolderKinds.Entity, "admin", Now).Value;

    private static ItemHolder OrgHolder => new(HolderKind.Entity, Guid.NewGuid().ToString(), L("Acme"), 2, "organization");

    [Fact]
    public void Issue_numbers_items_per_type_and_year_and_sets_validity()
    {
        var type = Agency();
        var first = RegistryItem.Issue(type, OrgHolder, """{"principal":"Sony"}""", Guid.NewGuid(), "wf", Now).Value;
        var second = RegistryItem.Issue(type, OrgHolder, "{}", null, "wf", Now).Value;
        var nextYear = RegistryItem.Issue(type, OrgHolder, "{}", null, "wf", Now.AddYears(1)).Value;

        Assert.Equal("AGN-2026-000001", first.Number);
        Assert.Equal("AGN-2026-000002", second.Number);
        Assert.Equal("AGN-2027-000001", nextYear.Number);
        Assert.Equal(Now.AddMonths(12), first.ExpiresAt);
        Assert.Equal(RegistryItemAction.Issued, Assert.Single(first.History).Action);
    }

    [Fact]
    public void Holder_kind_must_be_allowed_by_the_type()
    {
        var result = RegistryItem.Issue(Agency(), new ItemHolder(HolderKind.Person, "citizen-1", L("Sara")), "{}", null, "wf", Now);
        Assert.Equal("Registry.HolderNotAllowed", result.Error.Code);
    }

    [Fact]
    public void Renewal_extends_from_the_current_expiry_or_from_now_when_already_expired()
    {
        var item = RegistryItem.Issue(Agency(), OrgHolder, "{}", null, "wf", Now).Value;

        item.Renew(12, null, "wf", Now.AddMonths(11));
        Assert.Equal(Now.AddMonths(24), item.ExpiresAt); // early renewal keeps the remaining month

        Assert.True(item.ExpireIfDue(Now.AddMonths(25)));
        Assert.Equal(RegistryItemStatus.Expired, item.Status);
        item.Renew(12, null, "wf", Now.AddMonths(26));
        Assert.Equal(RegistryItemStatus.Active, item.Status);
        Assert.Equal(Now.AddMonths(38), item.ExpiresAt);
    }

    [Fact]
    public void Status_changes_follow_the_lifecycle()
    {
        var item = RegistryItem.Issue(Agency(), OrgHolder, "{}", null, "wf", Now).Value;

        Assert.True(item.ChangeStatus(RegistryItemStatus.Suspended, "inspection", null, "staff", Now).IsSuccess);
        Assert.True(item.ChangeStatus(RegistryItemStatus.Active, null, null, "staff", Now).IsSuccess);
        Assert.True(item.ChangeStatus(RegistryItemStatus.Revoked, "fraud", null, "staff", Now).IsSuccess);
        Assert.Equal("Registry.InvalidStatusChange", item.ChangeStatus(RegistryItemStatus.Active, null, null, "staff", Now).Error.Code);
        Assert.Equal("Registry.ItemEnded", item.Renew(12, null, "wf", Now).Error.Code);
        Assert.Equal(["Issued", "Suspended", "Resumed", "Revoked"], item.History.Select(h => h.Action.ToString()));
    }

    [Fact]
    public void Records_get_a_random_verification_code_and_a_status_as_it_stands_now()
    {
        var item = RegistryItem.Issue(Agency(), OrgHolder, "{}", null, "wf", Now).Value;
        var other = RegistryItem.Issue(Agency(), OrgHolder, "{}", null, "wf", Now).Value;

        Assert.Equal(item.VerificationCode, Dsp.Platform.Domain.VerificationCodes.Normalize(item.VerificationCode));
        Assert.NotEqual(item.VerificationCode, other.VerificationCode);
        Assert.False(item.EnsureVerificationCode());                       // already has one

        Assert.Equal((RegistryItemStatus.Active, (DateTimeOffset?)null), (item.EffectiveStatus(Now), item.StatusSince(Now)));
        Assert.Equal((RegistryItemStatus.Expired, item.ExpiresAt), (item.EffectiveStatus(Now.AddMonths(13)), item.StatusSince(Now.AddMonths(13))));

        item.ChangeStatus(RegistryItemStatus.Suspended, "inspection", null, "staff", Now.AddDays(1));
        item.ChangeStatus(RegistryItemStatus.Active, null, null, "staff", Now.AddDays(2));
        item.ChangeStatus(RegistryItemStatus.Suspended, "again", null, "staff", Now.AddDays(3));
        Assert.Equal(Now.AddDays(3), item.StatusSince(Now.AddDays(4)));     // the latest suspension, not the first
    }

    [Theory]
    [InlineData("xnla-uql8 d5bf", "XNLAUQL8D5BF")]
    [InlineData("XNLAUQL8D5BF", "XNLAUQL8D5BF")]
    [InlineData("XNLAUQL8D5B0", null)]   // 0 is not in the alphabet
    [InlineData("TL-2026-000123", null)] // a record number is not a code
    [InlineData("", null)]
    public void Verification_codes_are_normalised(string input, string? expected) =>
        Assert.Equal(expected, Dsp.Platform.Domain.VerificationCodes.Normalize(input));

    [Fact]
    public void Expiry_is_idempotent_and_ignores_items_without_validity()
    {
        var item = RegistryItem.Issue(Agency(), OrgHolder, "{}", null, "wf", Now).Value;
        Assert.False(item.ExpireIfDue(Now.AddMonths(6)));
        Assert.True(item.ExpireIfDue(Now.AddMonths(13)));
        Assert.False(item.ExpireIfDue(Now.AddMonths(14)));

        var certificate = RegistryItemType.Create("equivalency", L("Equivalency"), null, "EQV", null, HolderKinds.Person, "admin", Now).Value;
        var forever = RegistryItem.Issue(certificate, new ItemHolder(HolderKind.Person, "c-1", L("Sara")), "{}", null, "wf", Now).Value;
        Assert.Null(forever.ExpiresAt);
        Assert.False(forever.ExpireIfDue(Now.AddYears(50)));
    }

    [Fact]
    public void Child_items_need_a_live_parent_of_the_right_type_held_by_the_same_holder()
    {
        var licenceType = RegistryItemType.Create("trade-licence", L("Licence"), null, "TL", 12, HolderKinds.Entity, "admin", Now).Value;
        var branchType = RegistryItemType.Create("branch", L("Branch"), null, "BR", null, HolderKinds.Entity, "admin", Now).Value;
        Assert.True(branchType.SetParentType("trade-licence", "admin", Now).IsSuccess);
        Assert.True(branchType.SetParentType("branch", "admin", Now).IsFailure);

        var holder = OrgHolder;
        var licence = RegistryItem.Issue(licenceType, holder, "{}", null, "wf", Now).Value;
        var other = RegistryItem.Issue(licenceType, OrgHolder, "{}", null, "wf", Now).Value;

        Assert.Equal("Registry.ParentRequired", RegistryItem.Issue(branchType, holder, "{}", null, "wf", Now).Error.Code);
        Assert.Equal("Registry.ParentHolder", RegistryItem.Issue(branchType, holder, "{}", null, "wf", Now, other).Error.Code);
        Assert.Equal("Registry.ParentNotAllowed", RegistryItem.Issue(licenceType, holder, "{}", null, "wf", Now, licence).Error.Code);

        var branch = RegistryItem.Issue(branchType, holder, """{"emirate":"Dubai"}""", null, "wf", Now, licence).Value;
        Assert.Equal(licence.Id, branch.ParentItemId);
        Assert.Equal("BR-2026-000001", branch.Number);

        licence.ChangeStatus(RegistryItemStatus.Revoked, "closed", null, "staff", Now);
        Assert.Equal("Registry.ItemEnded", RegistryItem.Issue(branchType, holder, "{}", null, "wf", Now, licence).Error.Code);
    }

    [Fact]
    public void Terms_are_limited_by_the_types_maximum()
    {
        var licence = RegistryItemType.Create("trade-licence", L("Licence"), null, "TL", 12, HolderKinds.Entity, "admin", Now).Value;
        Assert.Equal("Registry.TermNotAllowed", licence.CheckTerm(36).Error.Code); // no maximum: the default is the longest
        Assert.True(licence.SetMaxTerm(6, "admin", Now).IsFailure);              // below the default validity
        Assert.True(licence.SetMaxTerm(36, "admin", Now).IsSuccess);
        Assert.True(licence.CheckTerm(36).IsSuccess);
        Assert.Equal("Registry.TermNotAllowed", licence.CheckTerm(48).Error.Code);

        var item = RegistryItem.Issue(licence, OrgHolder, "{}", null, "wf", Now, months: 24).Value;
        Assert.Equal(Now.AddMonths(24), item.ExpiresAt);
        Assert.Equal("Registry.TermNotAllowed", RegistryItem.Issue(licence, OrgHolder, "{}", null, "wf", Now, months: 60).Error.Code);

        Assert.True(licence.Update(L("Licence"), null, "TL", 48, HolderKinds.Entity, "admin", Now).IsFailure); // validity above the maximum

        var certificate = RegistryItemType.Create("equivalency", L("Equivalency"), null, "EQV", null, HolderKinds.Person, "admin", Now).Value;
        Assert.True(certificate.SetMaxTerm(12, "admin", Now).IsFailure);          // does not expire
        Assert.Equal("Registry.NoTerm", certificate.CheckTerm(12).Error.Code);
    }

    [Fact]
    public void Expiry_reminders_are_sent_once_per_threshold_and_reset_on_renewal()
    {
        var licence = RegistryItemType.Create("trade-licence", L("Licence"), null, "TL", 12, HolderKinds.Entity, "admin", Now).Value;
        Assert.True(licence.SetReminders([7, 60, 30], null, null, "admin", Now).IsSuccess);
        Assert.Equal([60, 30, 7], licence.ReminderDays);
        Assert.Equal(RegistryItemType.DefaultReminderTitle, licence.ReminderTitle); // defaults are stored, so admins can edit them

        var item = RegistryItem.Issue(licence, OrgHolder, "{}", null, "wf", Now).Value; // expires Now + 12 months
        var expires = item.ExpiresAt!.Value;
        Assert.Null(item.TakeDueReminder(licence.ReminderDays, expires.AddDays(-90)));
        Assert.Equal(60, item.TakeDueReminder(licence.ReminderDays, expires.AddDays(-59)));
        Assert.Null(item.TakeDueReminder(licence.ReminderDays, expires.AddDays(-58)));
        Assert.Equal(7, item.TakeDueReminder(licence.ReminderDays, expires.AddDays(-5))); // 30 was missed: only the most urgent is sent
        Assert.Null(item.TakeDueReminder(licence.ReminderDays, expires.AddDays(-4)));

        item.Renew(12, null, "wf", expires.AddDays(-4));
        Assert.Empty(item.RemindersSent);
        var certificate = RegistryItemType.Create("equivalency", L("Equivalency"), null, "EQV", null, HolderKinds.Person, "admin", Now).Value;
        Assert.True(certificate.SetReminders([30], null, null, "admin", Now).IsFailure); // never expires
    }

    [Fact]
    public void Record_types_can_be_limited_to_some_entity_types()
    {
        var agency = Agency();
        agency.SetHolderEntityTypes(["organization"], "admin", Now);
        Assert.True(RegistryItem.Issue(agency, OrgHolder, "{}", null, "wf", Now).IsSuccess);
        var association = new ItemHolder(HolderKind.Entity, Guid.NewGuid().ToString(), L("Club"), 1, "association");
        Assert.Equal("Registry.HolderNotAllowed", RegistryItem.Issue(agency, association, "{}", null, "wf", Now).Error.Code);
    }

    [Fact]
    public void Item_type_codes_and_prefixes_are_validated()
    {
        Assert.True(RegistryItemType.Create("Bad Code", L("x"), null, "AGN", 12, HolderKinds.Any, "a", Now).IsFailure);
        Assert.True(RegistryItemType.Create("ok-code", L("x"), null, "a1", 12, HolderKinds.Any, "a", Now).IsFailure);
        Assert.True(RegistryItemType.Create("ok-code", L("x"), null, "OK", 0, HolderKinds.Any, "a", Now).IsFailure);
    }
}
