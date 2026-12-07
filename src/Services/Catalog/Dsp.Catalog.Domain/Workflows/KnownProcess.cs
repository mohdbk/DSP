using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Catalog.Domain.Workflows;

/// <summary>
/// The Catalog's local copy of a Service Studio process, kept from the Workflow service's ProcessPublished /
/// ProcessDeactivated events (database per service: the Catalog never reads the Workflow database). Services may only be
/// published with a workflow that is known and active here.
/// </summary>
public sealed class KnownProcess : AggregateRoot<string>
{
    private KnownProcess() { } // EF Core

    public LocalizedText Name { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public int PublishedVersion { get; private set; }

    /// <summary>Time of the last applied event; older events (redelivered or out of order) are ignored.</summary>
    public DateTimeOffset ChangedAt { get; private set; }

    public static KnownProcess Published(string id, LocalizedText name, int version, DateTimeOffset at) =>
        new() { Id = id, Name = name, IsActive = true, PublishedVersion = version, ChangedAt = at };

    /// <summary>A deactivation that arrived before its publish: remembered so the late publish (older timestamp) is ignored.</summary>
    public static KnownProcess Tombstone(string id, DateTimeOffset at) =>
        new() { Id = id, Name = LocalizedText.Empty, IsActive = false, PublishedVersion = 0, ChangedAt = at };

    /// <summary>Applies a publish/activation; returns false when the event is older than what is already known.</summary>
    public bool ApplyPublished(LocalizedText name, int version, DateTimeOffset at)
    {
        if (at < ChangedAt)
        {
            return false;
        }

        (Name, PublishedVersion, IsActive, ChangedAt) = (name, version, true, at);
        return true;
    }

    public bool ApplyDeactivated(DateTimeOffset at)
    {
        if (at < ChangedAt)
        {
            return false;
        }

        (IsActive, ChangedAt) = (false, at);
        return true;
    }
}

public static class WorkflowErrors
{
    public static Error Unavailable(string workflowId, bool known) => Error.Validation(
        "Catalog.WorkflowUnavailable",
        known
            ? $"Workflow '{workflowId}' is deactivated. Activate it in the Service Studio or choose another workflow."
            : $"Workflow '{workflowId}' does not exist or has not been published in the Service Studio.",
        new Dictionary<string, string[]> { ["application/workflow/definitionId"] = [known ? "This workflow is deactivated." : "Unknown or unpublished workflow."] });
}
