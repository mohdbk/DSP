using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Calendar;

namespace Dsp.Workflow.Application.Calendar;

public sealed record HolidayDto(Guid Id, DateOnly From, DateOnly To, LocalizedText Name);

public sealed record DayHoursDto(DayOfWeek Day, TimeOnly Start, TimeOnly End);

public sealed record SpecialHoursDto(Guid Id, DateOnly From, DateOnly To, TimeOnly Start, TimeOnly End, LocalizedText Name);

public sealed record WorkingCalendarDto(
    string TimeZoneId, IReadOnlyList<DayHoursDto> WeeklyHours, IReadOnlyList<HolidayDto> Holidays, IReadOnlyList<SpecialHoursDto> SpecialPeriods,
    DateTimeOffset UpdatedAt, string UpdatedBy);

internal static class CalendarMapping
{
    public static WorkingCalendarDto ToDto(this WorkingCalendar c) => new(
        c.TimeZoneId,
        [.. c.WeeklyHours.Select(d => new DayHoursDto(d.Day, d.Start, d.End))],
        [.. c.Holidays.OrderBy(h => h.From).Select(h => new HolidayDto(h.Id, h.From, h.To, h.Name))],
        [.. c.SpecialPeriods.OrderBy(p => p.From).Select(p => new SpecialHoursDto(p.Id, p.From, p.To, p.Start, p.End, p.Name))],
        c.UpdatedAt, c.UpdatedBy);
}

public sealed record GetWorkingCalendarQuery : IQuery<WorkingCalendarDto>;

internal sealed class GetWorkingCalendarHandler(IWorkingCalendarRepository calendars, IUnitOfWork uow) : IQueryHandler<GetWorkingCalendarQuery, WorkingCalendarDto>
{
    public async Task<Result<WorkingCalendarDto>> Handle(GetWorkingCalendarQuery query, CancellationToken cancellationToken)
    {
        var calendar = await calendars.GetOrCreateAsync(cancellationToken);
        await uow.SaveChangesAsync(cancellationToken); // persists the default on first use
        return calendar.ToDto();
    }
}

public sealed record UpdateWorkingCalendarCommand(string TimeZoneId, IReadOnlyList<DayHoursDto> WeeklyHours) : ICommand<WorkingCalendarDto>;

internal sealed class UpdateWorkingCalendarHandler(IWorkingCalendarRepository calendars, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<UpdateWorkingCalendarCommand, WorkingCalendarDto>
{
    public async Task<Result<WorkingCalendarDto>> Handle(UpdateWorkingCalendarCommand c, CancellationToken cancellationToken)
    {
        var calendar = await calendars.GetOrCreateAsync(cancellationToken);
        var result = calendar.Update(c.TimeZoneId, [.. (c.WeeklyHours ?? []).Select(d => new DayHours(d.Day, d.Start, d.End))], user.UserId, clock.GetUtcNow());
        if (result.IsFailure)
        {
            return result.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return calendar.ToDto();
    }
}

public sealed record AddHolidayCommand(DateOnly From, DateOnly? To, LocalizedText Name) : ICommand<WorkingCalendarDto>;

internal sealed class AddHolidayHandler(IWorkingCalendarRepository calendars, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<AddHolidayCommand, WorkingCalendarDto>
{
    public async Task<Result<WorkingCalendarDto>> Handle(AddHolidayCommand c, CancellationToken cancellationToken)
    {
        var calendar = await calendars.GetOrCreateAsync(cancellationToken);
        var added = calendar.AddHoliday(c.From, c.To ?? c.From, c.Name ?? LocalizedText.Empty, user.UserId, clock.GetUtcNow(), languages.RequiredCodes);
        if (added.IsFailure)
        {
            return added.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return calendar.ToDto();
    }
}

public sealed record RemoveHolidayCommand(Guid Id) : ICommand<WorkingCalendarDto>;

internal sealed class RemoveHolidayHandler(IWorkingCalendarRepository calendars, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<RemoveHolidayCommand, WorkingCalendarDto>
{
    public async Task<Result<WorkingCalendarDto>> Handle(RemoveHolidayCommand c, CancellationToken cancellationToken)
    {
        var calendar = await calendars.GetOrCreateAsync(cancellationToken);
        var removed = calendar.RemoveHoliday(c.Id, user.UserId, clock.GetUtcNow());
        if (removed.IsFailure)
        {
            return removed.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return calendar.ToDto();
    }
}

public sealed record AddSpecialHoursCommand(DateOnly From, DateOnly To, TimeOnly Start, TimeOnly End, LocalizedText Name) : ICommand<WorkingCalendarDto>;

internal sealed class AddSpecialHoursHandler(IWorkingCalendarRepository calendars, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<AddSpecialHoursCommand, WorkingCalendarDto>
{
    public async Task<Result<WorkingCalendarDto>> Handle(AddSpecialHoursCommand c, CancellationToken cancellationToken)
    {
        var calendar = await calendars.GetOrCreateAsync(cancellationToken);
        var added = calendar.AddSpecialHours(c.From, c.To, c.Start, c.End, c.Name ?? LocalizedText.Empty, user.UserId, clock.GetUtcNow(), languages.RequiredCodes);
        if (added.IsFailure)
        {
            return added.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return calendar.ToDto();
    }
}

public sealed record RemoveSpecialHoursCommand(Guid Id) : ICommand<WorkingCalendarDto>;

internal sealed class RemoveSpecialHoursHandler(IWorkingCalendarRepository calendars, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<RemoveSpecialHoursCommand, WorkingCalendarDto>
{
    public async Task<Result<WorkingCalendarDto>> Handle(RemoveSpecialHoursCommand c, CancellationToken cancellationToken)
    {
        var calendar = await calendars.GetOrCreateAsync(cancellationToken);
        var removed = calendar.RemoveSpecialHours(c.Id, user.UserId, clock.GetUtcNow());
        if (removed.IsFailure)
        {
            return removed.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return calendar.ToDto();
    }
}
