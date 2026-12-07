using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Domain.Calendar;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Domain.Tests;

public class WorkingCalendarTests
{
    private static readonly TimeSpan Dubai = TimeSpan.FromHours(4);
    private static DateTimeOffset At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, Dubai); // Dec 2026: 7th is a Monday
    private static WorkingCalendar Calendar() => WorkingCalendar.CreateDefault(DateTimeOffset.UtcNow); // Mon–Fri 07:30–15:30, Asia/Dubai

    // Default week: Monday–Thursday 07:30–15:30, Friday 07:30–12:00 (UAE federal government).

    [Fact]
    public void Working_hours_follow_each_days_opening_hours()
    {
        var c = Calendar();
        Assert.Equal(At(7, 12), c.Add(At(7, 10), new ProcessDuration(2, DurationUnit.WorkingHours)));      // same day
        Assert.Equal(At(8, 9), c.Add(At(7, 14), new ProcessDuration(3, DurationUnit.WorkingHours)));       // 1.5h Mon + 1.5h from Tue 07:30
        Assert.Equal(At(14, 9, 30), c.Add(At(11, 10), new ProcessDuration(4, DurationUnit.WorkingHours))); // Friday closes at 12:00 → Monday
        Assert.Equal(At(8, 9, 30), c.Add(At(7, 20), new ProcessDuration(2, DurationUnit.WorkingHours)));   // after hours: counts from opening
    }

    [Fact]
    public void Working_days_keep_the_time_of_day_within_each_days_hours()
    {
        var c = Calendar();
        Assert.Equal(At(8, 10), c.Add(At(7, 10), new ProcessDuration(1, DurationUnit.WorkingDays)));
        Assert.Equal(At(14, 10), c.Add(At(9, 10), new ProcessDuration(3, DurationUnit.WorkingDays)));   // Wed → Mon over the weekend
        Assert.Equal(At(11, 12), c.Add(At(10, 14), new ProcessDuration(1, DurationUnit.WorkingDays)));  // Thu 14:00 → Fri, which closes at 12:00
        Assert.Equal(At(8, 7, 30), c.Add(At(5, 18), new ProcessDuration(1, DurationUnit.WorkingDays))); // Saturday: from Monday's opening

        c.AddHoliday(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 11), LocalizedText.Of(("en", "National holiday")), "admin", DateTimeOffset.UtcNow);
        Assert.False(c.IsWorkingDay(new DateOnly(2026, 12, 10)));
        Assert.Equal(At(15, 10), c.Add(At(9, 10), new ProcessDuration(2, DurationUnit.WorkingDays)));   // Thu–Fri holiday, weekend → Tue
    }

    [Fact]
    public void Special_periods_change_the_hours_of_working_days()
    {
        var c = Calendar();
        Assert.True(c.AddSpecialHours(new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 18), new TimeOnly(9, 0), new TimeOnly(14, 0),
            LocalizedText.Of(("en", "Ramadan hours")), "admin", DateTimeOffset.UtcNow).IsSuccess);
        Assert.Equal((new TimeOnly(9, 0), new TimeOnly(14, 0)), c.HoursOn(new DateOnly(2026, 12, 18)));  // Friday too
        Assert.Null(c.HoursOn(new DateOnly(2026, 12, 19)));                                            // Saturday stays closed
        Assert.Equal(At(15, 10), c.Add(At(14, 13), new ProcessDuration(2, DurationUnit.WorkingHours))); // 1h Mon (to 14:00) + 1h from Tue 09:00
        Assert.True(c.AddSpecialHours(new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 20), new TimeOnly(9, 0), new TimeOnly(13, 0),
            LocalizedText.Of(("en", "Overlap")), "admin", DateTimeOffset.UtcNow).IsFailure);
    }

    [Fact]
    public void Calendar_time_ignores_the_working_week()
    {
        var c = Calendar();
        Assert.Equal(At(12, 20), c.Add(At(11, 20), new ProcessDuration(24, DurationUnit.Hours)));
        Assert.Equal(At(14, 20), c.Add(At(11, 20), new ProcessDuration(3, DurationUnit.Days)));
    }

    [Fact]
    public void Subtracting_walks_back_through_working_time()
    {
        var c = Calendar();
        Assert.Equal(At(7, 14), c.Subtract(At(8, 9), new ProcessDuration(3, DurationUnit.WorkingHours)));
        Assert.Equal(At(11, 10), c.Subtract(At(14, 9, 30), new ProcessDuration(4, DurationUnit.WorkingHours)));
        Assert.Equal(At(9, 10), c.Subtract(At(14, 10), new ProcessDuration(3, DurationUnit.WorkingDays)));
    }

    [Fact]
    public void Settings_and_periods_are_validated()
    {
        var c = Calendar();
        var now = DateTimeOffset.UtcNow;
        Assert.True(c.Update("Asia/Dubai", [], "a", now).IsFailure);
        Assert.True(c.Update("Asia/Dubai", [new(DayOfWeek.Monday, new TimeOnly(16, 0), new TimeOnly(8, 0))], "a", now).IsFailure);
        Assert.True(c.Update("Asia/Dubai", [new(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(9, 0)), new(DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(11, 0))], "a", now).IsFailure);
        Assert.True(c.Update("Mars/Olympus", [new(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(16, 0))], "a", now).IsFailure);
        Assert.True(c.Update("Asia/Dubai", [new(DayOfWeek.Tuesday, new TimeOnly(8, 0), new TimeOnly(14, 0)), new(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(16, 0))], "a", now).IsSuccess);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Tuesday], c.WeeklyHours.Select(d => d.Day));
        Assert.True(c.AddHoliday(new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 1), LocalizedText.Of(("en", "x")), "a", now).IsFailure);
        Assert.True(c.RemoveHoliday(Guid.NewGuid(), "a", now).IsFailure);
    }
}
