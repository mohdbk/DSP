using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Domain.Tests;

public class WorkflowProcessTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);
    private static readonly string[] Languages = ["ar", "en"];

    private static ProcessDefinition Sample() => ProcessValidatorTests.Sample();

    private static WorkflowProcess NewProcess() => WorkflowProcess.Create(Sample(), "analyst", Now).Value;

    [Fact]
    public void Create_starts_with_an_active_unpublished_draft()
    {
        var process = NewProcess();

        Assert.Equal("standard-approval", process.Id);
        Assert.True(process.IsActive);
        Assert.Null(process.PublishedVersion);
        Assert.Equal(1, process.Draft!.Version);
        Assert.Equal("Standard approval", process.Name.Get("en"));
    }

    [Theory]
    [InlineData("Not Kebab")]
    [InlineData("dsp-default-approval")]
    public void Create_rejects_invalid_or_reserved_ids(string id)
    {
        var result = WorkflowProcess.Create(Sample() with { Id = id }, "analyst", Now);

        Assert.True(result.IsFailure);
        Assert.Equal("Processes.InvalidId", result.Error.Code);
    }

    [Fact]
    public void Incomplete_drafts_can_be_saved_but_not_published()
    {
        var process = NewProcess();
        var broken = Sample() with { Start = "nowhere" };

        Assert.True(process.SaveDraft(broken, "analyst", Now).IsSuccess);
        var prepare = process.PrepareToPublish(Languages);

        Assert.True(prepare.IsFailure);
        Assert.Equal("Processes.Invalid", prepare.Error.Code);
        Assert.Contains("start", prepare.Error.Details!.Keys);
    }

    [Fact]
    public void Validation_errors_are_keyed_by_step_and_field()
    {
        var process = NewProcess();
        var noArabic = Sample() with
        {
            Steps = [.. Sample().Steps.Select(s => s is TaskStep t ? t with { Title = LocalizedText.Of(("en", "Review")) } : s)],
        };
        process.SaveDraft(noArabic, "analyst", Now);

        var error = process.PrepareToPublish(Languages).Error;

        Assert.Contains("steps.review.title", error.Details!.Keys);
    }

    [Fact]
    public void Process_id_cannot_change()
    {
        var process = NewProcess();

        var result = process.SaveDraft(Sample() with { Id = "other-process" }, "analyst", Now);

        Assert.Equal("Processes.IdImmutable", result.Error.Code);
    }

    [Fact]
    public void Publish_records_the_engine_version_and_the_next_save_opens_a_new_draft()
    {
        var process = NewProcess();
        Assert.True(process.PrepareToPublish(Languages).IsSuccess);

        Assert.True(process.Publish(engineVersion: 3, "publisher", Now).IsSuccess);
        Assert.Equal(1, process.PublishedVersion);
        Assert.Equal(3, process.Published!.EngineVersion);
        Assert.Equal("publisher", process.Published.PublishedBy);
        Assert.Null(process.Draft);
        Assert.Single(process.DomainEvents.OfType<ProcessPublishedDomainEvent>());

        process.SaveDraft(Sample() with { Name = LocalizedText.Of(("en", "Renamed"), ("ar", "معدل")) }, "analyst", Now.AddHours(1));
        Assert.Equal(2, process.Draft!.Version);
        Assert.Equal("Standard approval", process.Name.Get("en")); // listing shows the published name until v2 is published

        process.Publish(engineVersion: 4, "publisher", Now.AddHours(2));
        Assert.Equal(2, process.PublishedVersion);
        Assert.Equal(ProcessVersionState.Retired, process.Versions.Single(v => v.Version == 1).State);
        Assert.Equal("Renamed", process.Name.Get("en"));
    }

    [Fact]
    public void Discarding_needs_a_published_version()
    {
        var process = NewProcess();
        Assert.Equal("Processes.CannotDiscardOnlyVersion", process.DiscardDraft("analyst", Now).Error.Code);

        process.Publish(1, "publisher", Now);
        Assert.Equal(ProcessErrors.NoDraft, process.DiscardDraft("analyst", Now).Error);

        process.SaveDraft(Sample(), "analyst", Now);
        Assert.True(process.DiscardDraft("analyst", Now).IsSuccess);
        Assert.Null(process.Draft);
    }

    [Fact]
    public void Deactivate_and_activate()
    {
        var process = NewProcess();
        Assert.Equal(ProcessErrors.NotPublished, process.Activate(1, "publisher", Now).Error);

        process.Publish(1, "publisher", Now);
        process.ClearDomainEvents();

        process.Deactivate("publisher", Now);
        Assert.False(process.IsActive);
        Assert.Single(process.DomainEvents.OfType<ProcessDeactivatedDomainEvent>());

        process.Activate(2, "publisher", Now);
        Assert.True(process.IsActive);
        Assert.Equal(2, process.Published!.EngineVersion);
    }

    [Fact]
    public void Restoring_an_old_version_copies_it_into_a_new_draft()
    {
        var process = NewProcess();
        process.Publish(1, "publisher", Now);
        process.SaveDraft(Sample() with { Name = LocalizedText.Of(("en", "Renamed"), ("ar", "معدل")) }, "analyst", Now);
        process.Publish(2, "publisher", Now);

        Assert.True(process.RestoreVersion(1, "analyst", Now).IsSuccess);

        Assert.Equal(3, process.Draft!.Version);
        Assert.Equal("Standard approval", process.Draft.Definition.Name.Get("en"));
        Assert.Equal(ProcessVersionState.Retired, process.Versions.Single(v => v.Version == 1).State); // history untouched
        Assert.Equal(ProcessErrors.VersionNotFound(9), process.RestoreVersion(9, "analyst", Now).Error);
        Assert.Equal("Processes.AlreadyDraft", process.RestoreVersion(3, "analyst", Now).Error.Code);
    }
}
