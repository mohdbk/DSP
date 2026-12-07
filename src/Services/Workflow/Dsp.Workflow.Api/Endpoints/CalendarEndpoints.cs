using Dsp.Contracts.Access;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;
using Dsp.Workflow.Application.Calendar;

namespace Dsp.Workflow.Api.Endpoints;

/// <summary>The working calendar used by SLAs and timers in working time (stored in the database, edited in the back office).</summary>
internal sealed class CalendarEndpoints : IEndpointModule
{
    public sealed record CalendarRequest(string TimeZoneId, IReadOnlyList<DayHoursDto> WeeklyHours);

    public sealed record SpecialHoursRequest(DateOnly From, DateOnly? To, TimeOnly Start, TimeOnly End, LocalizedText Name);

    public sealed record HolidayRequest(DateOnly From, DateOnly? To, LocalizedText Name);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var calendar = app.MapGroup("/api/workflow/calendar").WithTags("Working calendar");

        calendar.MapGet("/", async (IQueryHandler<GetWorkingCalendarQuery, WorkingCalendarDto> h, CancellationToken ct) =>
                (await h.Handle(new GetWorkingCalendarQuery(), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.View);

        calendar.MapPut("/", async (CalendarRequest r, ICommandHandler<UpdateWorkingCalendarCommand, WorkingCalendarDto> h, CancellationToken ct) =>
                (await h.Handle(new UpdateWorkingCalendarCommand(r.TimeZoneId, r.WeeklyHours), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.ManageCalendar);

        calendar.MapPost("/holidays", async (HolidayRequest r, ICommandHandler<AddHolidayCommand, WorkingCalendarDto> h, CancellationToken ct) =>
                (await h.Handle(new AddHolidayCommand(r.From, r.To, r.Name), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.ManageCalendar);

        calendar.MapPost("/special-hours", async (SpecialHoursRequest r, ICommandHandler<AddSpecialHoursCommand, WorkingCalendarDto> h, CancellationToken ct) =>
                (await h.Handle(new AddSpecialHoursCommand(r.From, r.To ?? r.From, r.Start, r.End, r.Name), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.ManageCalendar);

        calendar.MapDelete("/special-hours/{id:guid}", async (Guid id, ICommandHandler<RemoveSpecialHoursCommand, WorkingCalendarDto> h, CancellationToken ct) =>
                (await h.Handle(new RemoveSpecialHoursCommand(id), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.ManageCalendar);

        calendar.MapDelete("/holidays/{id:guid}", async (Guid id, ICommandHandler<RemoveHolidayCommand, WorkingCalendarDto> h, CancellationToken ct) =>
                (await h.Handle(new RemoveHolidayCommand(id), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.ManageCalendar);
    }
}
