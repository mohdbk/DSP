using Dsp.Access.Domain.Roles;
using Dsp.Contracts.Access;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Access.Application.Roles;

// LocalizedText serialises as a { "<language>": "<text>" } map (any number of languages).

public sealed record MeDto(string UserId, LocalizedText Name, IReadOnlyList<string> Groups, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);

public sealed record PermissionDto(string Code, string Group, IReadOnlyDictionary<string, string> Name);

public sealed record RoleDto(Guid Id, string Code, LocalizedText Name, LocalizedText? Description, IReadOnlyList<string> Permissions, bool IsSystem, int AssignmentCount);

public sealed record RoleInput(string? Code, LocalizedText? Name, LocalizedText? Description, IReadOnlyList<string>? Permissions);

public sealed record AssignmentDto(Guid Id, Guid RoleId, string RoleCode, PrincipalType PrincipalType, string PrincipalId, string PrincipalName, DateTimeOffset CreatedAt, string CreatedBy);

public sealed record AssignmentInput(Guid RoleId, PrincipalType PrincipalType, string? PrincipalId, string? PrincipalName);

internal static class AccessMapping
{
    public static readonly IReadOnlySet<string> KnownPermissions = Permissions.All.Select(p => p.Code).ToHashSet(StringComparer.Ordinal);

    public static RoleDto ToDto(this Role r, int assignmentCount) =>
        new(r.Id, r.Code, r.Name, r.Description, [.. r.Permissions], r.IsSystem, assignmentCount);

    public static AssignmentDto ToDto(this RoleAssignment a, string roleCode) =>
        new(a.Id, a.RoleId, roleCode, a.PrincipalType, a.PrincipalId, a.PrincipalName, a.CreatedAt, a.CreatedBy);

    public static LocalizedText OrEmpty(this LocalizedText? text) => text ?? LocalizedText.Empty;
}

public static class AccessErrors
{
    public static Dsp.Platform.Domain.Error RoleNotFound(Guid id) => Dsp.Platform.Domain.Error.NotFound("Access.RoleNotFound", $"Role '{id}' was not found.");

    public static Dsp.Platform.Domain.Error AssignmentNotFound(Guid id) => Dsp.Platform.Domain.Error.NotFound("Access.AssignmentNotFound", $"Assignment '{id}' was not found.");

    public static Dsp.Platform.Domain.Error DuplicateCode(string code) => Dsp.Platform.Domain.Error.Conflict("Access.DuplicateCode", $"A role with code '{code}' already exists.");

    public static readonly Dsp.Platform.Domain.Error DuplicateAssignment = Dsp.Platform.Domain.Error.Conflict("Access.DuplicateAssignment", "This principal already has the role.");
}
