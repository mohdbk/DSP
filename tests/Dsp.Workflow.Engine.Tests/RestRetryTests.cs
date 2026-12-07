using Dsp.Workflow.Application.Abstractions;

namespace Dsp.Workflow.Engine.Tests;

public sealed class RestRetryTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(408, true)]
    [InlineData(429, true)]
    [InlineData(502, true)]
    [InlineData(503, true)]
    [InlineData(504, true)]
    [InlineData(400, false)]
    [InlineData(404, false)]
    [InlineData(500, false)]
    [InlineData(200, false)]
    public void Only_failures_that_may_pass_on_their_own_are_retried(int status, bool transient) =>
        Assert.Equal(transient, RestRetry.IsTransient(new RestCallResult(status, null, null)));

    [Fact]
    public void Waits_double_up_to_30_seconds_and_follow_retry_after_up_to_a_minute()
    {
        Assert.Equal([2, 4, 8, 16, 30], Enumerable.Range(1, 5).Select(a => (int)RestRetry.Delay(a, null).TotalSeconds));
        Assert.Equal(TimeSpan.FromSeconds(7), RestRetry.Delay(1, TimeSpan.FromSeconds(7)));
        Assert.Equal(TimeSpan.FromSeconds(60), RestRetry.Delay(1, TimeSpan.FromMinutes(10)));
        Assert.Equal(TimeSpan.FromSeconds(2), RestRetry.Delay(1, TimeSpan.FromSeconds(-5))); // a date in the past
    }
}
