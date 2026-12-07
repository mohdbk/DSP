namespace Dsp.Workflow.Domain.Processes;

public static class Durations
{
    /// <summary>
    /// A rough length in calendar hours, for validation and comparisons only (working time is about 8 hours a day and
    /// 5 days a week); due times are computed with the working calendar.
    /// </summary>
    public static double ApproximateHours(ProcessDuration d) => d.Unit switch
    {
        DurationUnit.Hours => d.Amount,
        DurationUnit.Days => d.Amount * 24.0,
        DurationUnit.WorkingHours => d.Amount * 24.0 / 8 * 7 / 5,
        DurationUnit.WorkingDays => d.Amount * 24.0 * 7 / 5,
        _ => double.MaxValue,
    };
}
