using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Application.Processes;

/// <summary>
/// Checks what a process refers to outside itself, which the format validator cannot see: the connections its external
/// calls use must exist and be active. Run when the Studio validates and again when publishing.
/// </summary>
internal static class ProcessReferences
{
    public static async Task<IReadOnlyList<ProcessIssue>> CheckAsync(ProcessDefinition definition, IRestConnectorRepository connectors, CancellationToken cancellationToken)
    {
        var calls = definition.Steps.OfType<RestStep>().Where(r => !string.IsNullOrWhiteSpace(r.Connector)).ToList();
        if (calls.Count == 0)
        {
            return [];
        }

        var known = (await connectors.ListAsync(cancellationToken)).ToDictionary(c => c.Id, StringComparer.Ordinal);
        var issues = new List<ProcessIssue>();
        foreach (var call in calls)
        {
            if (!known.TryGetValue(call.Connector, out var connector))
            {
                issues.Add(new ProcessIssue(ProcessIssueSeverity.Error, "rest-connector-missing",
                    $"There is no connection '{call.Connector}'. Create it under Connections, or choose another one.", call.Id, "connector"));
            }
            else if (!connector.IsActive)
            {
                issues.Add(new ProcessIssue(ProcessIssueSeverity.Error, "rest-connector-inactive",
                    $"The connection '{call.Connector}' is switched off. Switch it on under Connections, or choose another one.", call.Id, "connector"));
            }
        }

        return issues;
    }
}
