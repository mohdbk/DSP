using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;
using Elsa.Common.Models;
using Elsa.Workflows;
using Elsa.Workflows.Management;
using Elsa.Workflows.Management.Filters;
using Microsoft.Extensions.Logging;

namespace Dsp.Workflow.Infrastructure.Engine.Processes;

/// <summary>
/// Publishes compiled DSP processes through Elsa's public management API (the same path Elsa's REST API uses), so
/// versioning, trigger indexing and caching stay Elsa's responsibility.
/// </summary>
internal sealed class ElsaProcessDeployer(
    IWorkflowDefinitionPublisher publisher,
    IWorkflowDefinitionStore store,
    IActivitySerializer serializer,
    ILogger<ElsaProcessDeployer> logger) : IProcessDeployer
{
    /// <summary>Marks engine definitions generated from a DSP process (read-only in Elsa's API: edit the process instead).</summary>
    public const string SourceProperty = "dsp:source";
    public const string SourceValue = "process";

    public async Task<ProcessDeployment> DeployAsync(ProcessDefinition process, CancellationToken cancellationToken)
    {
        var root = ProcessCompiler.Compile(process);

        var existing = await store.FindAsync(new WorkflowDefinitionFilter { DefinitionId = process.Id }, cancellationToken);
        if (existing is not null && !IsGeneratedFromProcess(existing.CustomProperties))
        {
            // Never overwrite code-first or hand-made Elsa definitions.
            throw new InvalidOperationException($"Engine definition '{process.Id}' exists and was not generated from a DSP process; choose another process id.");
        }

        var definition = existing is null
            ? await publisher.NewAsync(root, cancellationToken)
            : await publisher.GetDraftAsync(process.Id, VersionOptions.Latest, cancellationToken)
              ?? throw new InvalidOperationException($"Elsa returned no draft for '{process.Id}'.");

        definition.DefinitionId = process.Id;
        definition.Name = process.Name.Get("en", "ar");
        definition.Description = process.Description?.Get("en", "ar");
        definition.StringData = serializer.Serialize(root);
        definition.IsReadonly = true;
        definition.CustomProperties[SourceProperty] = SourceValue;
        definition.CustomProperties["dsp:processFormat"] = process.Format;

        var result = await publisher.PublishAsync(definition, cancellationToken);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Elsa rejected process '{process.Id}': {string.Join("; ", result.ValidationErrors.Select(e => e.Message))}");
        }

        logger.LogInformation("Deployed process {ProcessId} as engine version {Version}", process.Id, definition.Version);
        return new ProcessDeployment(definition.DefinitionId, definition.Version);
    }

    private static bool IsGeneratedFromProcess(IDictionary<string, object> properties) =>
        properties.TryGetValue(SourceProperty, out var source) && source?.ToString() == SourceValue;

    public async Task RetractAsync(string processId, CancellationToken cancellationToken)
    {
        var published = await store.FindAsync(
            new WorkflowDefinitionFilter { DefinitionId = processId, VersionOptions = VersionOptions.Published }, cancellationToken);
        if (published is null)
        {
            return;
        }

        await publisher.RetractAsync(published, cancellationToken);
        logger.LogInformation("Retracted process {ProcessId} (engine version {Version})", processId, published.Version);
    }
}
