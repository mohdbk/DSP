using Dsp.Access.Domain.Roles;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Access.Domain.Tests;

public class RoleTests
{
    private static readonly IReadOnlySet<string> Known = new HashSet<string> { "catalog.view", "catalog.edit", "tasks.work", "access.view" };
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly string[] Required = ["ar", "en"];
    private static readonly LocalizedText Name = LocalizedText.Of(("en", "Reviewer"), ("ar", "مراجع"));

    [Fact]
    public void Create_with_valid_data_normalises_code_and_deduplicates_permissions()
    {
        var role = Role.Create(" Reviewers ", Name, null, ["tasks.work", "catalog.view", "tasks.work"], Known, Required, false, "admin", Now);

        Assert.True(role.IsSuccess);
        Assert.Equal("reviewers", role.Value.Code);
        Assert.Equal(["catalog.view", "tasks.work"], role.Value.Permissions);
        Assert.False(role.Value.IsSystem);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("has space")]
    [InlineData("under_score")]
    public void Create_rejects_invalid_codes(string code)
    {
        var role = Role.Create(code, Name, null, [], Known, Required, false, "admin", Now);

        Assert.True(role.IsFailure);
        Assert.Equal(ErrorType.Validation, role.Error.Type);
        Assert.Contains("code", role.Error.Details!.Keys);
    }

    [Fact]
    public void Create_rejects_unknown_permissions()
    {
        var role = Role.Create("reviewers", Name, null, ["catalog.view", "nuclear.launch"], Known, Required, false, "admin", Now);

        Assert.True(role.IsFailure);
        Assert.Contains("nuclear.launch", role.Error.Details!["permissions"][0]);
    }

    [Fact]
    public void Create_requires_the_name_in_every_required_language()
    {
        var role = Role.Create("reviewers", LocalizedText.Of(("en", "Reviewer"), ("ar", " ")), null, [], Known, Required, false, "admin", Now);

        Assert.True(role.IsFailure);
        Assert.Contains("name/ar", role.Error.Details!.Keys);
        Assert.DoesNotContain("name/en", role.Error.Details!.Keys);
    }

    [Fact]
    public void A_third_language_is_enforced_once_it_is_required()
    {
        string[] withFrench = ["ar", "en", "fr"];

        var missing = Role.Create("reviewers", Name, null, [], Known, withFrench, false, "admin", Now);
        Assert.True(missing.IsFailure);
        Assert.Contains("name/fr", missing.Error.Details!.Keys);

        var complete = Role.Create("reviewers", LocalizedText.Of(("en", "Reviewer"), ("ar", "مراجع"), ("fr", "Réviseur")),
            null, [], Known, withFrench, false, "admin", Now);
        Assert.True(complete.IsSuccess);
        Assert.Equal("Réviseur", complete.Value.Name.Get("fr"));
    }

    [Fact]
    public void Description_is_optional_but_must_be_complete_when_given()
    {
        var none = Role.Create("reviewers", Name, LocalizedText.Empty, [], Known, Required, false, "admin", Now);
        Assert.True(none.IsSuccess);
        Assert.Null(none.Value.Description);

        var partial = Role.Create("reviewers", Name, LocalizedText.Of(("en", "Reviews things")), [], Known, Required, false, "admin", Now);
        Assert.True(partial.IsFailure);
        Assert.Contains("description/ar", partial.Error.Details!.Keys);
    }

    [Fact]
    public void System_roles_cannot_be_deleted()
    {
        var system = Role.Create("officer", Name, null, [], Known, Required, true, "system", Now).Value;
        var custom = Role.Create("reviewers", Name, null, [], Known, Required, false, "admin", Now).Value;

        Assert.True(system.EnsureDeletable().IsFailure);
        Assert.True(custom.EnsureDeletable().IsSuccess);
    }

    [Fact]
    public void Platform_admin_always_holds_every_permission()
    {
        var admin = Role.Create(Role.PlatformAdminCode, Name, null, ["catalog.view"], Known, Required, true, "system", Now).Value;
        Assert.Equal(Known.Order(), admin.Permissions.Order());

        admin.Update(Name, null, [], Known, Required, "someone", Now);
        Assert.Equal(Known.Order(), admin.Permissions.Order());
    }

    [Fact]
    public void Platform_admin_picks_up_new_catalogue_permissions()
    {
        var admin = Role.Create(Role.PlatformAdminCode, Name, null, [], Known, Required, true, "system", Now).Value;
        var extended = new HashSet<string>(Known) { "workflows.design" };

        Assert.True(admin.SyncWithCatalogue(extended, Now));
        Assert.Contains("workflows.design", admin.Permissions);
        Assert.False(admin.SyncWithCatalogue(extended, Now));
    }

    [Fact]
    public void Sync_with_catalogue_ignores_other_roles()
    {
        var role = Role.Create("reviewers", Name, null, ["catalog.view"], Known, Required, false, "admin", Now).Value;

        Assert.False(role.SyncWithCatalogue(Known, Now));
        Assert.Equal(["catalog.view"], role.Permissions);
    }

    [Fact]
    public void Assignment_requires_principal_id()
    {
        var assignment = RoleAssignment.Create(Guid.NewGuid(), PrincipalType.User, "  ", null, "admin", Now);

        Assert.True(assignment.IsFailure);
    }
}
