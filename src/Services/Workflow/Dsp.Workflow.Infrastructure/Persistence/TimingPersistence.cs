using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Application.Timers;
using Dsp.Workflow.Domain.Calendar;
using Dsp.Workflow.Domain.Timers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dsp.Workflow.Infrastructure.Persistence;

internal sealed class WorkingCalendarConfiguration : IEntityTypeConfiguration<WorkingCalendar>
{
    private static readonly ValueComparer<LocalizedText> TextComparer = new((a, b) => Equals(a, b), t => t.GetHashCode(), t => t);

    public void Configure(EntityTypeBuilder<WorkingCalendar> builder)
    {
        builder.ToTable("WorkingCalendars");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasMaxLength(50);
        builder.Property(c => c.TimeZoneId).HasMaxLength(100);
        builder.Property(c => c.WeeklyHours).HasJsonConversion();
        builder.Property(c => c.UpdatedBy).HasMaxLength(200);
        builder.Ignore(c => c.Holidays);
        builder.Ignore(c => c.SpecialPeriods);
        builder.OwnsMany<SpecialHours>("_specialHours", p =>
        {
            p.ToTable("SpecialHours");
            p.WithOwner().HasForeignKey("CalendarId");
            p.Property<string>("CalendarId").HasMaxLength(50);
            p.HasKey(x => x.Id);
            p.Property(x => x.Id).ValueGeneratedNever();
            p.Property(x => x.Name).HasConversion(t => t.ToJson(), json => LocalizedText.FromJson(json)).HasColumnType("nvarchar(max)")
                .Metadata.SetValueComparer(TextComparer);
        });
        builder.OwnsMany<Holiday>("_holidays", h =>
        {
            h.ToTable("Holidays");
            h.WithOwner().HasForeignKey("CalendarId");
            h.Property<string>("CalendarId").HasMaxLength(50); // same length as the calendar's key
            h.HasKey(x => x.Id);
            h.Property(x => x.Id).ValueGeneratedNever();
            h.Property(x => x.Name).HasConversion(t => t.ToJson(), json => LocalizedText.FromJson(json)).HasColumnType("nvarchar(max)")
                .Metadata.SetValueComparer(TextComparer);
        });
    }
}

internal sealed class WorkflowTimerConfiguration : IEntityTypeConfiguration<WorkflowTimer>
{
    public void Configure(EntityTypeBuilder<WorkflowTimer> builder)
    {
        builder.ToTable("Timers");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.WorkflowInstanceId).HasMaxLength(100);
        builder.Property(t => t.StepId).HasMaxLength(64);
        builder.Property(t => t.Kind).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(t => t.DueAt).HasFilter("[FiredAt] IS NULL AND [CancelledAt] IS NULL");
        builder.HasIndex(t => t.ApplicationId);
    }
}

internal sealed class QueueSettingsConfiguration : IEntityTypeConfiguration<Dsp.Workflow.Domain.Tasks.QueueSettings>
{
    public void Configure(EntityTypeBuilder<Dsp.Workflow.Domain.Tasks.QueueSettings> builder)
    {
        builder.ToTable("QueueSettings");
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Id).HasColumnName("Queue").HasMaxLength(100);
        builder.Property(q => q.Leaders).HasJsonConversion();
        builder.Property(q => q.Name)
            .HasConversion(v => v == null ? null : v.ToJson(), v => v == null ? null : LocalizedText.FromJson(v))
            .HasColumnType("nvarchar(max)");
        builder.Property(q => q.UpdatedBy).HasMaxLength(200);
    }
}

internal sealed class QueueSettingsRepository(WorkflowDbContext db) : IQueueSettingsRepository
{
    public async Task<Dsp.Workflow.Domain.Tasks.QueueSettings?> GetAsync(string queue, CancellationToken cancellationToken) =>
        db.QueueSettings.Local.FirstOrDefault(q => q.Id == queue) ?? await db.QueueSettings.FirstOrDefaultAsync(q => q.Id == queue, cancellationToken);

    public async Task<IReadOnlyList<Dsp.Workflow.Domain.Tasks.QueueSettings>> ListAsync(CancellationToken cancellationToken) =>
        await db.QueueSettings.AsNoTracking().ToListAsync(cancellationToken);

    public void Add(Dsp.Workflow.Domain.Tasks.QueueSettings settings) => db.QueueSettings.Add(settings);
}

internal sealed class WorkingCalendarRepository(WorkflowDbContext db, TimeProvider clock) : IWorkingCalendarRepository
{
    public async Task<WorkingCalendar> GetOrCreateAsync(CancellationToken cancellationToken)
    {
        if (db.WorkingCalendars.Local.FirstOrDefault(c => c.Id == WorkingCalendar.DefaultId) is { } local)
        {
            return local;
        }

        if (await db.WorkingCalendars.FirstOrDefaultAsync(c => c.Id == WorkingCalendar.DefaultId, cancellationToken) is { } stored)
        {
            stored.EnsureWeek(); // a row from before hours were per weekday gets the default week (saved with the next change)
            return stored;
        }

        var created = WorkingCalendar.CreateDefault(clock.GetUtcNow());
        db.WorkingCalendars.Add(created);
        return created;
    }
}

internal sealed class WorkflowTimerRepository(WorkflowDbContext db) : IWorkflowTimerRepository
{
    public async Task<WorkflowTimer?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.WorkflowTimers.Local.FirstOrDefault(t => t.Id == id) ?? await db.WorkflowTimers.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<WorkflowTimer>> ListDueAsync(DateTimeOffset now, int take, CancellationToken cancellationToken) =>
        await db.WorkflowTimers.AsNoTracking().Where(t => t.FiredAt == null && t.CancelledAt == null && t.DueAt <= now).OrderBy(t => t.DueAt).Take(take).ToListAsync(cancellationToken);

    public async Task<bool> TryFireAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.WorkflowTimers.Where(t => t.Id == id && t.FiredAt == null && t.CancelledAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.FiredAt, now), cancellationToken) == 1;

    public void Add(WorkflowTimer timer) => db.WorkflowTimers.Add(timer);
}

/// <summary>
/// The workflow clock: every 30 seconds fires due timers and applies task SLAs. Safe on several instances: each timer is
/// claimed with one conditional update before the engine is resumed, and SLA updates are idempotent.
/// </summary>
internal sealed class WorkflowClockService(IServiceScopeFactory scopes, ILogger<WorkflowClockService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var tick = await scope.ServiceProvider.GetRequiredService<ICommandHandler<WorkflowClockTickCommand, WorkflowClockTick>>()
                    .Handle(new WorkflowClockTickCommand(), stoppingToken);
                if (tick.IsSuccess && (tick.Value.TimersFired > 0 || tick.Value.TasksUpdated > 0))
                {
                    logger.LogInformation("Workflow clock: {Timers} timer(s) fired, {Tasks} task SLA update(s)", tick.Value.TimersFired, tick.Value.TasksUpdated);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Workflow clock tick failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
