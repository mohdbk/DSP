using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Access.Domain.Roles;

/// <summary>
/// A named set of permissions, created at runtime by administrators. Permissions themselves are fixed in code;
/// the set of valid codes is passed in (<c>knownPermissions</c>) so the domain stays free of the catalogue source.
/// Names/descriptions are multi-language; the languages that must be filled in (<c>requiredLanguages</c>) are platform
/// configuration, passed in by the application layer.
/// </summary>
public sealed partial class Role : AggregateRoot<Guid>
{
    public const string PlatformAdminCode = "platform-admin";

    private List<string> _permissions = [];

    private Role() { } // EF Core

    public string Code { get; private set; } = null!;
    public LocalizedText Name { get; private set; } = null!;
    public LocalizedText? Description { get; private set; }
    public bool IsSystem { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public string CreatedBy { get; private set; } = null!;
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;
    public IReadOnlyCollection<string> Permissions => _permissions;

    public bool IsPlatformAdmin => Code == PlatformAdminCode;

    public static Result<Role> Create(
        string code,
        LocalizedText name,
        LocalizedText? description,
        IEnumerable<string> permissions,
        IReadOnlySet<string> knownPermissions,
        IReadOnlyCollection<string> requiredLanguages,
        bool isSystem,
        string actor,
        DateTimeOffset now)
    {
        code = code.Trim().ToLowerInvariant();
        var errors = new Dictionary<string, string[]>();
        if (!CodePattern().IsMatch(code))
        {
            errors["code"] = ["Code must be 2-50 characters: lower-case letters, digits and dashes."];
        }

        var validated = Validate(name, description, permissions, knownPermissions, requiredLanguages, errors);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        var role = new Role
        {
            Id = Guid.CreateVersion7(),
            Code = code,
            IsSystem = isSystem,
            CreatedAt = now,
            CreatedBy = actor,
        };
        role.Apply(name, description, validated, knownPermissions, actor, now);
        return role;
    }

    public Result Update(
        LocalizedText name,
        LocalizedText? description,
        IEnumerable<string> permissions,
        IReadOnlySet<string> knownPermissions,
        IReadOnlyCollection<string> requiredLanguages,
        string actor,
        DateTimeOffset now)
    {
        var errors = new Dictionary<string, string[]>();
        var validated = Validate(name, description, permissions, knownPermissions, requiredLanguages, errors);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        Apply(name, description, validated, knownPermissions, actor, now);
        return Result.Success();
    }

    public Result EnsureDeletable() =>
        IsSystem
            ? Error.Conflict("Access.SystemRole", $"The system role '{Code}' cannot be deleted.")
            : Result.Success();

    /// <summary>Keeps platform-admin in step with the permission catalogue (new permissions are granted automatically).</summary>
    public bool SyncWithCatalogue(IReadOnlySet<string> knownPermissions, DateTimeOffset now)
    {
        if (!IsPlatformAdmin || _permissions.ToHashSet().SetEquals(knownPermissions))
        {
            return false;
        }

        _permissions = [.. knownPermissions.Order(StringComparer.Ordinal)];
        UpdatedAt = now;
        UpdatedBy = "system";
        return true;
    }

    private void Apply(LocalizedText name, LocalizedText? description, IReadOnlyCollection<string> permissions, IReadOnlySet<string> knownPermissions, string actor, DateTimeOffset now)
    {
        Name = name;
        Description = description is null || description.IsEmpty ? null : description;

        // platform-admin always holds every permission, whatever was submitted.
        _permissions = IsPlatformAdmin ? [.. knownPermissions.Order(StringComparer.Ordinal)] : [.. permissions.Order(StringComparer.Ordinal)];
        UpdatedAt = now;
        UpdatedBy = actor;
    }

    private static List<string> Validate(
        LocalizedText name,
        LocalizedText? description,
        IEnumerable<string> permissions,
        IReadOnlySet<string> knownPermissions,
        IReadOnlyCollection<string> requiredLanguages,
        Dictionary<string, string[]> errors)
    {
        foreach (var language in name.MissingLanguages(requiredLanguages))
        {
            errors[$"name/{language}"] = [$"Name is required in '{language}'."];
        }

        // The description is optional, but once given it must exist in every required language.
        if (description is { IsEmpty: false })
        {
            foreach (var language in description.MissingLanguages(requiredLanguages))
            {
                errors[$"description/{language}"] = [$"Description is required in '{language}' when a description is given."];
            }
        }

        var distinct = permissions.Select(p => p.Trim()).Where(p => p.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        var unknown = distinct.Where(p => !knownPermissions.Contains(p)).ToList();
        if (unknown.Count > 0)
        {
            errors["permissions"] = [$"Unknown permissions: {string.Join(", ", unknown)}."];
        }

        return distinct;
    }

    private static Error Invalid(Dictionary<string, string[]> errors) =>
        Error.Validation("Access.InvalidRole", "The role is invalid.", errors);

    [GeneratedRegex("^[a-z0-9-]{2,50}$")]
    private static partial Regex CodePattern();
}
