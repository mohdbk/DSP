using Dsp.Platform.Domain;

namespace Dsp.Access.Domain.Roles;

public enum PrincipalType
{
    User,
    Group,
}

/// <summary>Grants a role to an AD user (UPN/subject) or an AD group (name or SID as emitted by AD FS).</summary>
public sealed class RoleAssignment : AggregateRoot<Guid>
{
    private RoleAssignment() { } // EF Core

    public Guid RoleId { get; private set; }
    public PrincipalType PrincipalType { get; private set; }
    public string PrincipalId { get; private set; } = null!;
    public string PrincipalName { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public string CreatedBy { get; private set; } = null!;

    public static Result<RoleAssignment> Create(Guid roleId, PrincipalType type, string principalId, string? principalName, string actor, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(principalId) || principalId.Length > 256)
        {
            return Error.Validation("Access.InvalidPrincipal", "A principal id (1-256 characters) is required.",
                new Dictionary<string, string[]> { ["principalId"] = ["A principal id (1-256 characters) is required."] });
        }

        var id = principalId.Trim();
        return new RoleAssignment
        {
            Id = Guid.CreateVersion7(),
            RoleId = roleId,
            PrincipalType = type,
            PrincipalId = id,
            PrincipalName = string.IsNullOrWhiteSpace(principalName) ? id : principalName.Trim(),
            CreatedAt = now,
            CreatedBy = actor,
        };
    }

    public bool Matches(IReadOnlySet<string> userIdentifiers, IReadOnlySet<string> groups) =>
        PrincipalType == PrincipalType.User ? userIdentifiers.Contains(PrincipalId) : groups.Contains(PrincipalId);
}
