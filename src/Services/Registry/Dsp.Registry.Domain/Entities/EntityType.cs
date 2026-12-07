using System.Text.Json;
using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Registry.Domain.Entities;

/// <summary>
/// A kind of entity people act for — organisation, establishment, association, family file… — defined in the back office:
/// the identifiers that make an entity unique, the profile form (JSON Schema), whether staff must verify new entities, and
/// the roles representatives can have. One generic model instead of a table per kind.
/// </summary>
public sealed partial class EntityType : AggregateRoot<string>
{
    public const int MaxIdentifiers = 5;
    public const int MaxRoles = 10;

    private EntityType() { } // EF Core

    public LocalizedText Name { get; private set; } = null!;
    public LocalizedText? Description { get; private set; }

    /// <summary>Fields that identify an entity; together they are unique within the type (e.g. trade licence + issuing authority).</summary>
    public List<EntityIdentifier> Identifiers { get; private set; } = [];

    /// <summary>JSON Schema of the profile (the rest of what is known about an entity), rendered as the profile form.</summary>
    public string ProfileSchema { get; private set; } = """{"type":"object"}""";

    public string ProfileUiSchema { get; private set; } = "{}";

    /// <summary>New entities stay "pending verification" (unusable) until staff verify them.</summary>
    public bool RequiresVerification { get; private set; }

    public List<EntityRole> Roles { get; private set; } = [];

    /// <summary>
    /// Code of the (hidden) service through which citizens register entities of this type from their profile; the request
    /// is reviewed by its workflow. Null = citizens register directly (with verification if required).
    /// </summary>
    public string? RegistrationServiceCode { get; private set; }

    /// <summary>Connector that looks an entity up in an external system by its identifiers (pre-fills name and profile), if any.</summary>
    public string? LookupConnectorCode { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    public EntityRole OwnerRole => Roles.First(r => r.IsOwner);

    public EntityRole? FindRole(string? code) => Roles.FirstOrDefault(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$")]
    private static partial Regex CodePattern();

    [GeneratedRegex("^[a-z][A-Za-z0-9]{0,39}$")]
    private static partial Regex KeyPattern();

    public static Result<EntityType> Create(
        string code, LocalizedText name, LocalizedText? description, IReadOnlyList<EntityIdentifier> identifiers, string? profileSchema,
        string? profileUiSchema, bool requiresVerification, IReadOnlyList<EntityRole> roles, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 64 || !CodePattern().IsMatch(code))
        {
            return EntityErrors.Field("code", Message.Of("entityType.code", "Use lower-case letters, digits and dashes, such as \"organization\"."));
        }

        var type = new EntityType { Id = code, IsActive = true };
        var updated = type.Update(name, description, identifiers, profileSchema, profileUiSchema, requiresVerification, roles, actor, now, requiredLanguages);
        return updated.IsFailure ? updated.Error : type;
    }

    public Result Update(
        LocalizedText name, LocalizedText? description, IReadOnlyList<EntityIdentifier> identifiers, string? profileSchema, string? profileUiSchema,
        bool requiresVerification, IReadOnlyList<EntityRole> roles, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        var errors = new FieldErrors();
        errors.RequireText("name", name, requiredLanguages);

        var ids = identifiers ?? [];
        if (ids.Count is 0 or > MaxIdentifiers) errors.Add("identifiers", "entityType.identifierCount", "Define 1 to {{max}} identifying fields.", ("max", MaxIdentifiers));
        else if (ids.Any(i => !KeyPattern().IsMatch(i.Key ?? string.Empty) || i.Label is null || i.Label.IsEmpty || !IsValidPattern(i.Pattern))
            || ids.GroupBy(i => i.Key).Any(g => g.Count() > 1))
            errors.Add("identifiers", "entityType.identifiers", "Each field needs a unique camelCase key, a name, and a valid pattern (if any).");

        var roleList = roles ?? [];
        if (roleList.Count is 0 or > MaxRoles) errors.Add("roles", "entityType.roleCount", "Define 1 to {{max}} representative roles.", ("max", MaxRoles));
        else if (roleList.Count(r => r.IsOwner) != 1) errors.Add("roles", "entityType.oneOwner", "Make exactly one role the owner role.");
        else if (roleList.Any(r => r.MaxAuthorizationMonths is < 1 or > 120)) errors.Add("roles", "entityType.authorisationMonths", "Set the longest authorisation to 1 to 120 months.");
        else if (roleList.Any(r => !CodePattern().IsMatch(r.Code ?? string.Empty) || r.Name is null || r.Name.IsEmpty)
            || roleList.GroupBy(r => r.Code).Any(g => g.Count() > 1))
            errors.Add("roles", "entityType.roles", "Each role needs a unique lower-case code and a name.");

        var schema = string.IsNullOrWhiteSpace(profileSchema) ? """{"type":"object"}""" : profileSchema.Trim();
        if (!IsJsonObject(schema)) errors.Add("profileSchema", "entityType.profileSchema", "The profile form must be a JSON object.");
        var ui = string.IsNullOrWhiteSpace(profileUiSchema) ? "{}" : profileUiSchema.Trim();
        if (!IsJsonObject(ui)) errors.Add("profileUiSchema", "entityType.profileUiSchema", "The profile layout must be a JSON object.");

        if (errors.Any)
        {
            return errors.ToError("Registry.InvalidEntityType");
        }

        (Name, Description, Identifiers, ProfileSchema, ProfileUiSchema, RequiresVerification, Roles, UpdatedAt, UpdatedBy) =
            (name!, description is { IsEmpty: false } ? description : null, [.. ids], schema, ui, requiresVerification,
             [.. roleList.Select(r => r with { CanManageOthers = r.CanManageOthers || r.IsOwner, CanSelfRegister = r.CanSelfRegister || r.IsOwner })], now, actor);
        return Result.Success();
    }

    public void SetActive(bool active, string actor, DateTimeOffset now) => (IsActive, UpdatedAt, UpdatedBy) = (active, now, actor);

    public void SetLookupConnector(string? connectorCode, string actor, DateTimeOffset now) =>
        (LookupConnectorCode, UpdatedAt, UpdatedBy) = (string.IsNullOrWhiteSpace(connectorCode) ? null : connectorCode.Trim(), now, actor);

    public void SetRegistrationService(string? serviceCode, string actor, DateTimeOffset now) =>
        (RegistrationServiceCode, UpdatedAt, UpdatedBy) = (string.IsNullOrWhiteSpace(serviceCode) ? null : serviceCode.Trim().ToUpperInvariant(), now, actor);

    /// <summary>Checks the role a registrant chose and the end of their authorisation against the role's rules.</summary>
    public Result<EntityRole> CheckRegistrantRole(string? roleCode, DateTimeOffset? validUntil, DateTimeOffset now)
    {
        var role = string.IsNullOrWhiteSpace(roleCode) ? OwnerRole : FindRole(roleCode);
        if (role is null || !role.CanSelfRegister)
        {
            return EntityErrors.Field("representative/roleCode", EntityErrors.ChooseRole(Roles.Where(r => r.CanSelfRegister).Select(r => r.Code)));
        }

        if (validUntil is { } until && until <= now)
        {
            return EntityErrors.Field("representative/validUntil", Message.Of("entity.untilFuture", "The authorisation must end in the future."));
        }

        if (role.MaxAuthorizationMonths is { } months && (validUntil is null || validUntil > now.AddMonths(months)))
        {
            return EntityErrors.Field("representative/validUntil", Message.Of("entity.untilWithin", "An authorisation for this role must end within {{months}} months.", ("months", months)));
        }

        return role;
    }

    /// <summary>Checks and normalises an entity's identifier values (all required; trimmed; upper-cased where configured).</summary>
    public Result<Dictionary<string, string>> NormalizeIdentifiers(IReadOnlyDictionary<string, string>? values)
    {
        var result = new Dictionary<string, string>();
        var errors = new FieldErrors();
        foreach (var field in Identifiers)
        {
            var raw = values is not null && values.TryGetValue(field.Key, out var v) ? v?.Trim() : null;
            if (string.IsNullOrEmpty(raw) || raw.Length > 100)
            {
                errors.Add($"identifiers.{field.Key}", "entity.identifier", "Enter a value of at most 100 characters.");
                continue;
            }

            var value = field.UpperCase ? raw.ToUpperInvariant() : raw;
            if (field.Pattern is { Length: > 0 } pattern && !Regex.IsMatch(value, pattern, RegexOptions.None, TimeSpan.FromMilliseconds(100)))
            {
                errors.Add($"identifiers.{field.Key}", Message.Of("validation.format", "The value is not in the expected format."));
                continue;
            }

            result[field.Key] = value;
        }

        return errors.Any ? errors.ToError("Registry.InvalidIdentifiers") : result;
    }

    /// <summary>The unique key of an entity of this type: type code and identifier values in definition order.</summary>
    public string IdentityKey(IReadOnlyDictionary<string, string> normalized) =>
        $"{Id}|{string.Join('|', Identifiers.Select(i => normalized[i.Key]))}";

    private static bool IsValidPattern(string? pattern)
    {
        if (string.IsNullOrEmpty(pattern))
        {
            return true;
        }

        try
        {
            _ = new Regex(pattern, RegexOptions.None, TimeSpan.FromMilliseconds(100));
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    internal static bool IsJsonObject(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

/// <summary>An identifying field of an entity type (e.g. "tradeLicenseNumber").</summary>
public sealed record EntityIdentifier(string Key, LocalizedText Label, string? Pattern = null, bool UpperCase = true);

/// <summary>
/// A role a representative can have (e.g. owner, partner, authorised signatory, third party).
/// <paramref name="CanSelfRegister"/>: a registrant may choose it when registering the entity (the owner role always can).
/// <paramref name="MaxAuthorizationMonths"/>: the longest authorisation (e.g. authorisation letter validity); null = no end required.
/// </summary>
public sealed record EntityRole(string Code, LocalizedText Name, bool IsOwner = false, bool CanManageOthers = false, bool CanSelfRegister = false, int? MaxAuthorizationMonths = null);
