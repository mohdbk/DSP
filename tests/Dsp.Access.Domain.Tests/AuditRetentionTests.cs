using Dsp.Access.Domain.Audit;

namespace Dsp.Access.Domain.Tests;

public class AuditRetentionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Defaults_keep_seven_years_then_archive_for_good()
    {
        var policy = AuditRetention.CreateDefault(Now);

        Assert.Equal(7, policy.KeepYears);
        Assert.Null(policy.ArchiveYears);
        Assert.Equal(Now.AddYears(-7), policy.ArchiveBefore(Now));
        Assert.Null(policy.DeleteBefore(Now));
    }

    [Fact]
    public void Archive_period_counts_after_the_log_period()
    {
        var policy = AuditRetention.CreateDefault(Now);

        Assert.True(policy.Update(5, 10, "admin", Now).IsSuccess);

        Assert.Equal(Now.AddYears(-5), policy.ArchiveBefore(Now));
        Assert.Equal(Now.AddYears(-15), policy.DeleteBefore(Now));
        Assert.Equal("admin", policy.UpdatedBy);
    }

    [Theory]
    [InlineData(0, null, "keepYears")]
    [InlineData(51, null, "keepYears")]
    [InlineData(7, 0, "archiveYears")]
    [InlineData(7, 51, "archiveYears")]
    public void Out_of_range_periods_are_refused(int keep, int? archive, string field)
    {
        var policy = AuditRetention.CreateDefault(Now);

        var result = policy.Update(keep, archive, "admin", Now);

        Assert.True(result.IsFailure);
        Assert.Contains(field, result.Error.Details!.Keys);
        Assert.Equal(7, policy.KeepYears);
    }
}
