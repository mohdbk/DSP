using Dsp.Access.Domain.Staff;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Access.Domain.Tests;

public class StaffMemberTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 8, 0, 0, TimeSpan.Zero);
    private static readonly LocalizedText Sara = LocalizedText.Of(("en", "Sara Ahmed"), ("ar", "سارة أحمد"));

    [Fact]
    public void A_first_sign_in_records_the_member_with_what_the_token_carries()
    {
        var member = StaffMember.FromSignIn(" sara@moet.gov.ae ", Sara, "Sara@MOET.gov.ae", ["Reviewers", "reviewers", " Finance "], Now).Value;

        Assert.Equal("sara@moet.gov.ae", member.UserId);
        Assert.Equal("sara@moet.gov.ae", member.Email);
        Assert.Equal(["Finance", "Reviewers"], member.Groups);
        Assert.Equal(StaffSource.SignIn, member.Source);
        Assert.True(member.IsActive);
        Assert.Equal(Now, member.LastSeenAt);
    }

    [Fact]
    public void A_member_without_a_name_in_the_token_is_listed_by_user_id()
    {
        var member = StaffMember.FromSignIn("omar", LocalizedText.Empty, null, [], Now).Value;

        Assert.Equal("omar", member.Name.Get("en"));
        Assert.True(StaffMember.FromSignIn("  ", Sara, null, [], Now).IsFailure);
        Assert.True(StaffMember.FromSignIn(new string('x', 257), Sara, null, [], Now).IsFailure);
    }

    [Fact]
    public void Later_sign_ins_save_only_when_something_changed_or_a_while_has_passed()
    {
        var member = StaffMember.FromSignIn("sara", Sara, "sara@moet.gov.ae", ["Reviewers"], Now).Value;

        Assert.False(member.SignedIn(Sara, "sara@moet.gov.ae", ["reviewers"], Now.AddMinutes(5)));
        Assert.True(member.SignedIn(Sara, "sara@moet.gov.ae", ["Reviewers", "Leaders"], Now.AddMinutes(10)));
        Assert.Equal(["Leaders", "Reviewers"], member.Groups);
        Assert.False(member.SignedIn(LocalizedText.Empty, null, ["Leaders", "Reviewers"], Now.AddHours(1)));
        Assert.Equal(Sara, member.Name);
        Assert.True(member.SignedIn(Sara, null, ["Leaders", "Reviewers"], Now.AddHours(13)));
        Assert.Equal(Now.AddHours(13), member.LastSeenAt);
    }

    [Fact]
    public void An_administrator_can_add_someone_before_they_sign_in_and_hide_them_later()
    {
        var member = StaffMember.Add("khalid", LocalizedText.Of(("en", "Khalid"), ("ar", "خالد")), "not-an-email", "admin", Now).Value;

        Assert.Equal(StaffSource.Added, member.Source);
        Assert.Null(member.Email);
        Assert.Null(member.LastSeenAt);
        Assert.True(StaffMember.Add("khalid", LocalizedText.Empty, null, "admin", Now).IsFailure);

        member.SetActive(false);
        Assert.False(member.IsActive);

        Assert.True(member.SignedIn(LocalizedText.Of(("en", "Khalid Saeed")), null, [], Now.AddDays(1)));
        Assert.Equal("Khalid Saeed", member.Name.Get("en"));
        Assert.False(member.IsActive);
    }
}
