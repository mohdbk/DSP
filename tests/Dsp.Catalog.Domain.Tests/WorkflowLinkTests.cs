using Dsp.Catalog.Application.Abstractions;
using Dsp.Catalog.Application.Workflows;
using Dsp.Catalog.Domain.Services;
using Dsp.Catalog.Domain.Workflows;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Catalog.Domain.Tests;

public class WorkflowLinkTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);
    private static readonly LocalizedText Name = LocalizedText.Of(("en", "Standard approval"), ("ar", "الموافقة القياسية"));

    private sealed class Processes : IKnownProcessRepository
    {
        private readonly Dictionary<string, KnownProcess> _items = [];

        public Task<KnownProcess?> GetAsync(string id, CancellationToken cancellationToken) => Task.FromResult(_items.GetValueOrDefault(id));

        public Task<IReadOnlyList<KnownProcess>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<KnownProcess>>([.. _items.Values]);

        public void Add(KnownProcess process) => _items[process.Id] = process;
    }

    private static ServiceDocument Document(string? workflowId, string mode = "internal")
    {
        var workflow = workflowId is null ? string.Empty : ",\"workflow\":{\"definitionId\":\"" + workflowId + "\"}";
        return ServiceDocument.Load(
            "{\"code\":\"SVC-1\",\"slug\":\"svc-one\",\"name\":{\"en\":\"S\",\"ar\":\"خ\"},\"summary\":{\"en\":\"S\",\"ar\":\"خ\"},\"topic\":\"general\"," +
            "\"application\":{\"mode\":\"" + mode + "\",\"externalUrl\":\"https://example.gov.ae\",\"form\":{\"schema\":{\"type\":\"object\"}}" + workflow + "}}");
    }

    // ---- event ordering

    [Fact]
    public void Older_events_are_ignored()
    {
        var process = KnownProcess.Published("p", Name, 2, T0.AddMinutes(10));

        Assert.False(process.ApplyDeactivated(T0));                        // stale deactivation
        Assert.True(process.IsActive);
        Assert.False(process.ApplyPublished(Name, 1, T0.AddMinutes(5)));    // stale publish
        Assert.Equal(2, process.PublishedVersion);

        Assert.True(process.ApplyDeactivated(T0.AddMinutes(20)));
        Assert.False(process.IsActive);
        Assert.True(process.ApplyPublished(Name, 2, T0.AddMinutes(30)));    // re-activated
        Assert.True(process.IsActive);
    }

    [Fact]
    public async Task A_deactivation_overtaking_its_publish_wins()
    {
        var processes = new Processes();
        var uow = new NoOpUnitOfWork();

        await new ApplyProcessDeactivatedHandler(processes, uow).Handle(new("p", T0.AddMinutes(5)), default);
        await new ApplyProcessPublishedHandler(processes, uow).Handle(new("p", Name.Values, 1, T0), default);

        var process = await processes.GetAsync("p", default);
        Assert.False(process!.IsActive);
    }

    // ---- availability

    [Theory]
    [InlineData(null)]                     // platform default
    [InlineData("dsp-default-approval")]   // platform, named
    public async Task Platform_workflows_are_always_available(string? workflowId) =>
        Assert.True((await new WorkflowAvailability(new Processes()).CheckAsync(Document(workflowId), default)).IsSuccess);

    [Fact]
    public async Task External_services_need_no_workflow() =>
        Assert.True((await new WorkflowAvailability(new Processes()).CheckAsync(Document("anything", mode: "external"), default)).IsSuccess);

    [Fact]
    public async Task Unknown_and_deactivated_processes_block_publishing()
    {
        var processes = new Processes();
        var availability = new WorkflowAvailability(processes);

        var unknown = await availability.CheckAsync(Document("standard-approval"), default);
        Assert.Equal("Catalog.WorkflowUnavailable", unknown.Error.Code);
        Assert.Contains("application/workflow/definitionId", unknown.Error.Details!.Keys);

        processes.Add(KnownProcess.Published("standard-approval", Name, 1, T0));
        Assert.True((await availability.CheckAsync(Document("standard-approval"), default)).IsSuccess);

        (await processes.GetAsync("standard-approval", default))!.ApplyDeactivated(T0.AddMinutes(1));
        var inactive = await availability.CheckAsync(Document("standard-approval"), default);
        Assert.Equal("service.workflowOff", inactive.Error.FieldMessages!["application/workflow/definitionId"][0].Key);
    }

    [Fact]
    public async Task Options_list_platform_workflows_first_and_hide_tombstones()
    {
        var processes = new Processes();
        processes.Add(KnownProcess.Published("standard-approval", Name, 3, T0));
        processes.Add(KnownProcess.Tombstone("ghost", T0));

        var options = (await new ListWorkflowOptionsHandler(processes, new LanguageSettings().Normalize(), new Dsp.Platform.Infrastructure.Lists.ListExecutor())
            .Handle(new(Dsp.Platform.Application.Lists.ListRequest.Default), default)).Value.Items;

        Assert.Equal(["dsp-default-approval", "standard-approval"], options.Select(o => o.Id));
        Assert.Equal(WorkflowKind.Platform, options[0].Kind);
        Assert.Equal(3, options[1].PublishedVersion);
    }

    private sealed class NoOpUnitOfWork : Dsp.Platform.Application.Abstractions.IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
    }
}
