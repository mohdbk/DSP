using Dsp.Access.Domain.Roles;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Access.Domain.Tests;

public class EffectiveAccessTests
{
    private static readonly IReadOnlySet<string> Known = new HashSet<string> { "catalog.view", "catalog.edit", "tasks.view", "tasks.work" };
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private static Role NewRole(string code, params string[] permissions) =>
        Role.Create(code, LocalizedText.Of(("en", code), ("ar", code)), null, permissions, Known, ["ar", "en"], false, "admin", Now).Value;

    private static RoleAssignment Assign(Role role, PrincipalType type, string id) =>
        RoleAssignment.Create(role.Id, type, id, null, "admin", Now).Value;

    [Fact]
    public void Union_of_user_and_group_assignments()
    {
        var editors = NewRole("editors", "catalog.view", "catalog.edit");
        var officers = NewRole("officers", "tasks.view", "tasks.work", "catalog.view");
        var unrelated = NewRole("unrelated", "catalog.edit");

        var access = EffectiveAccess.Compute(
            [editors, officers, unrelated],
            [Assign(editors, PrincipalType.User, "Ahmed@MOEC.gov.ae"), Assign(officers, PrincipalType.Group, "DSP-Officers"), Assign(unrelated, PrincipalType.Group, "Other")],
            userIdentifiers: ["ahmed@moec.gov.ae", "S-1-5-21-123"],
            groups: ["dsp-officers"]);

        Assert.Equal(["editors", "officers"], access.Roles.Order());
        Assert.Equal(["catalog.edit", "catalog.view", "tasks.view", "tasks.work"], access.Permissions.Order());
    }

    [Fact]
    public void User_assignment_does_not_match_a_group_with_the_same_name()
    {
        var editors = NewRole("editors", "catalog.edit");

        var access = EffectiveAccess.Compute([editors], [Assign(editors, PrincipalType.User, "dsp-officers")], ["someone"], ["dsp-officers"]);

        Assert.Empty(access.Roles);
        Assert.Empty(access.Permissions);
    }

    [Fact]
    public void No_assignments_means_no_access()
    {
        var access = EffectiveAccess.Compute([NewRole("editors", "catalog.edit")], [], ["user"], ["group"]);

        Assert.Empty(access.Permissions);
    }

    [Fact]
    public void Assignment_to_a_deleted_role_is_ignored()
    {
        var ghost = NewRole("ghost", "catalog.edit");

        var access = EffectiveAccess.Compute([], [Assign(ghost, PrincipalType.User, "user")], ["user"], []);

        Assert.Empty(access.Roles);
    }
}
