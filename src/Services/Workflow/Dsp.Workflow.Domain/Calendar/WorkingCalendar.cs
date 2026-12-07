using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Domain.Calendar;

/// <summary>
/// The working calendar used for SLAs and timers in working time: time zone, opening hours per weekday, special periods
/// with different hours (e.g. Ramadan) and holidays. Stored in the database and managed in the back office (one
/// calendar, id "default").
/// <list type="bullet">
/// <item>Working hours count actual open minutes, day by day.</item>
/// <item>Working days count whole working days at the same time of day, clamped to that day's hours: Monday 10:00 plus 1
/// working day is Tuesday 10:00. Anything received outside working hours starts counting at the next opening.</item>
/// </list>
/// </summary>
public sealed class WorkingCalendar : AggregateRoot<string>
{
    public const string DefaultId = "default";
    private const int MaxDaysScanned = 3660;
    private readonly List<Holiday> _holidays = [];
    private readonly List<SpecialHours> _specialHours = [];

    private WorkingCalendar() { } // EF Core

    public string TimeZoneId { get; private set; } = "Asia/Dubai";

    /// <summary>Opening hours per weekday; a day that is not listed is closed.</summary>
    public List<DayHours> WeeklyHours { get; private set; } = [];

    public IReadOnlyList<Holiday> Holidays => _holidays;
    public IReadOnlyList<SpecialHours> SpecialPeriods => _specialHours;
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    /// <summary>UAE federal government default: Monday–Thursday 07:30–15:30, Friday 07:30–12:00, Asia/Dubai.</summary>
    public static IReadOnlyList<DayHours> DefaultWeek { get; } =
    [
        new(DayOfWeek.Monday, new TimeOnly(7, 30), new TimeOnly(15, 30)),
        new(DayOfWeek.Tuesday, new TimeOnly(7, 30), new TimeOnly(15, 30)),
        new(DayOfWeek.Wednesday, new TimeOnly(7, 30), new TimeOnly(15, 30)),
        new(DayOfWeek.Thursday, new TimeOnly(7, 30), new TimeOnly(15, 30)),
        new(DayOfWeek.Friday, new TimeOnly(7, 30), new TimeOnly(12, 0)),
    ];

    public static WorkingCalendar CreateDefault(DateTimeOffset now) => new()
    {
        Id = DefaultId,
        WeeklyHours = [.. DefaultWeek],
        UpdatedAt = now,
        UpdatedBy = "seed",
    };

    /// <summary>Restores the default week when none is stored (e.g. rows written before hours were per weekday).</summary>
    public bool EnsureWeek()
    {
        if (WeeklyHours.Count > 0)
        {
            return false;
        }

        WeeklyHours = [.. DefaultWeek];
        return true;
    }

    public Result Update(string timeZoneId, IReadOnlyCollection<DayHours> weeklyHours, string actor, DateTimeOffset now)
    {
        var errors = new FieldErrors();
        if (!TryFindZone(timeZoneId, out _)) errors.Add("timeZoneId", "calendar.timeZone", "Choose a time zone, such as Asia/Dubai.");
        var week = (weeklyHours ?? []).ToList();
        if (week.Count == 0) errors.Add("weeklyHours", "calendar.oneDay", "Open at least one day.");
        else if (week.Any(d => !Enum.IsDefined(d.Day)) || week.GroupBy(d => d.Day).Any(g => g.Count() > 1)) errors.Add("weeklyHours", "calendar.dayOnce", "List each weekday at most once.");
        if (week.Any(d => d.End <= d.Start)) errors.Add("weeklyHours", CalendarMessages.CloseAfterOpen);
        if (errors.Any)
        {
            return errors.ToError("Calendar.Invalid");
        }

        (TimeZoneId, WeeklyHours, UpdatedAt, UpdatedBy) = (timeZoneId, [.. week.OrderBy(d => ((int)d.Day + 6) % 7)], now, actor);
        return Result.Success();
    }

    public Result<Holiday> AddHoliday(DateOnly from, DateOnly to, LocalizedText name, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        if (CheckPeriod(from, to, name, maxDays: 31, requiredLanguages) is { } error)
        {
            return error;
        }

        var holiday = new Holiday(Guid.CreateVersion7(), from, to, name);
        _holidays.Add(holiday);
        (UpdatedAt, UpdatedBy) = (now, actor);
        return holiday;
    }

    public Result RemoveHoliday(Guid id, string actor, DateTimeOffset now)
    {
        if (_holidays.RemoveAll(h => h.Id == id) == 0)
        {
            return Error.NotFound("Calendar.HolidayNotFound", $"Holiday {id} was not found.");
        }

        (UpdatedAt, UpdatedBy) = (now, actor);
        return Result.Success();
    }

    /// <summary>Different opening hours for a period (e.g. Ramadan). Applies to days that are otherwise working days.</summary>
    public Result<SpecialHours> AddSpecialHours(DateOnly from, DateOnly to, TimeOnly start, TimeOnly end, LocalizedText name, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        if (CheckPeriod(from, to, name, maxDays: 62, requiredLanguages) is { } error)
        {
            return error;
        }

        if (end <= start)
        {
            return Error.Invalid("Calendar.InvalidPeriod", "end", CalendarMessages.CloseAfterOpen);
        }

        if (_specialHours.Any(p => from <= p.To && to >= p.From))
        {
            return Error.Conflict("Calendar.Overlap", "This period overlaps another special period.");
        }

        var period = new SpecialHours(Guid.CreateVersion7(), from, to, start, end, name);
        _specialHours.Add(period);
        (UpdatedAt, UpdatedBy) = (now, actor);
        return period;
    }

    public Result RemoveSpecialHours(Guid id, string actor, DateTimeOffset now)
    {
        if (_specialHours.RemoveAll(p => p.Id == id) == 0)
        {
            return Error.NotFound("Calendar.PeriodNotFound", $"Special period {id} was not found.");
        }

        (UpdatedAt, UpdatedBy) = (now, actor);
        return Result.Success();
    }

    /// <summary>Opening and closing time on a date, or null when closed (weekend day or holiday).</summary>
    public (TimeOnly Open, TimeOnly Close)? HoursOn(DateOnly date)
    {
        if (_holidays.Any(h => date >= h.From && date <= h.To) || WeeklyHours.FirstOrDefault(d => d.Day == date.DayOfWeek) is not { } day)
        {
            return null;
        }

        return _specialHours.FirstOrDefault(p => date >= p.From && date <= p.To) is { } special ? (special.Start, special.End) : (day.Start, day.End);
    }

    public bool IsWorkingDay(DateOnly date) => HoursOn(date) is not null;

    /// <summary>The moment <paramref name="duration"/> after <paramref name="from"/> (working units follow this calendar).</summary>
    public DateTimeOffset Add(DateTimeOffset from, ProcessDuration duration) => duration.Unit switch
    {
        DurationUnit.Hours => from.AddHours(duration.Amount),
        DurationUnit.Days => from.AddDays(duration.Amount),
        DurationUnit.WorkingHours => ShiftHours(from, TimeSpan.FromHours(duration.Amount), forward: true),
        DurationUnit.WorkingDays => ShiftDays(from, duration.Amount, forward: true),
        _ => throw new ArgumentOutOfRangeException(nameof(duration)),
    };

    /// <summary>The moment <paramref name="duration"/> before <paramref name="to"/> (e.g. a warning before a due time).</summary>
    public DateTimeOffset Subtract(DateTimeOffset to, ProcessDuration duration) => duration.Unit switch
    {
        DurationUnit.Hours => to.AddHours(-duration.Amount),
        DurationUnit.Days => to.AddDays(-duration.Amount),
        DurationUnit.WorkingHours => ShiftHours(to, TimeSpan.FromHours(duration.Amount), forward: false),
        DurationUnit.WorkingDays => ShiftDays(to, duration.Amount, forward: false),
        _ => throw new ArgumentOutOfRangeException(nameof(duration)),
    };

    private DateTimeOffset ShiftHours(DateTimeOffset instant, TimeSpan amount, bool forward)
    {
        var zone = Zone();
        var local = TimeZoneInfo.ConvertTime(instant, zone).DateTime;
        var remaining = amount;

        for (var scanned = 0; scanned < MaxDaysScanned; scanned++)
        {
            var date = DateOnly.FromDateTime(local);
            if (HoursOn(date) is { } hours)
            {
                var open = date.ToDateTime(hours.Open);
                var close = date.ToDateTime(hours.Close);
                if (forward && local < close)
                {
                    var start = local < open ? open : local;
                    if (remaining <= close - start)
                    {
                        return ToOffset(start + remaining, zone);
                    }

                    remaining -= close - start;
                }
                else if (!forward && local > open)
                {
                    var end = local > close ? close : local;
                    if (remaining <= end - open)
                    {
                        return ToOffset(end - remaining, zone);
                    }

                    remaining -= end - open;
                }
            }

            local = forward ? date.AddDays(1).ToDateTime(TimeOnly.MinValue) : date.AddDays(-1).ToDateTime(TimeOnly.MaxValue);
        }

        throw new InvalidOperationException("The working calendar has no working time within ten years.");
    }

    private DateTimeOffset ShiftDays(DateTimeOffset instant, int days, bool forward)
    {
        var zone = Zone();
        var (date, time) = Normalize(TimeZoneInfo.ConvertTime(instant, zone).DateTime, forward);
        for (var moved = 0; moved < days;)
        {
            date = date.AddDays(forward ? 1 : -1);
            if (Math.Abs(date.DayNumber - DateOnly.FromDateTime(instant.DateTime).DayNumber) > MaxDaysScanned)
            {
                throw new InvalidOperationException("The working calendar has no working time within ten years.");
            }

            moved += IsWorkingDay(date) ? 1 : 0;
        }

        var (open, close) = HoursOn(date)!.Value;
        var clamped = time < open ? open : time > close ? close : time;
        return ToOffset(date.ToDateTime(clamped), zone);
    }

    /// <summary>Moves a moment outside working hours to the next opening (forward) or the previous closing (backward).</summary>
    private (DateOnly Date, TimeOnly Time) Normalize(DateTime local, bool forward)
    {
        var date = DateOnly.FromDateTime(local);
        var time = TimeOnly.FromDateTime(local);
        for (var scanned = 0; scanned < MaxDaysScanned; scanned++)
        {
            if (HoursOn(date) is { } hours)
            {
                if (forward && time < hours.Close)
                {
                    return (date, time < hours.Open ? hours.Open : time);
                }

                if (!forward && time > hours.Open)
                {
                    return (date, time > hours.Close ? hours.Close : time);
                }
            }

            date = date.AddDays(forward ? 1 : -1);
            time = forward ? TimeOnly.MinValue : TimeOnly.MaxValue;
        }

        throw new InvalidOperationException("The working calendar has no working time within ten years.");
    }

    private static Error? CheckPeriod(DateOnly from, DateOnly to, LocalizedText name, int maxDays, IReadOnlyCollection<string>? requiredLanguages)
    {
        var errors = new FieldErrors();
        if (to < from || to.DayNumber - from.DayNumber > maxDays)
        {
            errors.Add("to", "calendar.period", "The last day must be on or after the first, and the period can last at most {{max}} days.", ("max", maxDays + 1));
        }

        errors.RequireText("name", name, requiredLanguages);
        return errors.Any ? errors.ToError("Calendar.InvalidPeriod") : null;
    }

    private TimeZoneInfo Zone() => TryFindZone(TimeZoneId, out var z) ? z : TimeZoneInfo.Utc;

    private static DateTimeOffset ToOffset(DateTime local, TimeZoneInfo zone)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        return new DateTimeOffset(unspecified, zone.GetUtcOffset(unspecified));
    }

    private static bool TryFindZone(string? id, out TimeZoneInfo zone)
    {
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(id ?? string.Empty);
            return true;
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            zone = TimeZoneInfo.Utc;
            return false;
        }
    }
}

/// <summary>Opening hours of one weekday.</summary>
public sealed record DayHours(DayOfWeek Day, TimeOnly Start, TimeOnly End);

/// <summary>A public holiday: one day or a range (e.g. Eid), inclusive. The office is closed.</summary>
public sealed record Holiday(Guid Id, DateOnly From, DateOnly To, LocalizedText Name);

/// <summary>Different opening hours over a period (e.g. Ramadan), inclusive; closed days stay closed.</summary>
public sealed record SpecialHours(Guid Id, DateOnly From, DateOnly To, TimeOnly Start, TimeOnly End, LocalizedText Name);

/// <summary>Messages in the Localization "errors" namespace (src/Web/locales/errors), translatable in the back office.</summary>
public static class CalendarMessages
{
    public static readonly Message CloseAfterOpen = new("calendar.closeAfterOpen", "Each day must close after it opens.");
}
