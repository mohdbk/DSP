using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;

namespace Dsp.Platform.Application.Audit;

/// <summary>
/// What the audit log needs to know about the current unit of work beyond the user: the use case being run (set around
/// every command handler) and, for API calls, the caller's address (set by the web pipeline).
/// </summary>
public interface IAuditContext
{
    /// <summary>"{module}.{command}" of the outermost command running in this scope.</summary>
    string? Action { get; set; }

    string? ClientAddress { get; set; }
}

internal sealed class AuditContext : IAuditContext
{
    public string? Action { get; set; }

    public string? ClientAddress { get; set; }
}

/// <summary>Names the use case for the audit log while a command runs. Nested commands keep the outer name.</summary>
internal sealed partial class AuditingCommandHandler<TCommand, TResponse>(ICommandHandler<TCommand, TResponse> inner, IAuditContext audit)
    : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    private static readonly ConcurrentDictionary<Type, string> Names = new();

    public async Task<Result<TResponse>> Handle(TCommand command, CancellationToken cancellationToken)
    {
        var previous = audit.Action;
        audit.Action ??= Names.GetOrAdd(typeof(TCommand), ActionName);
        try
        {
            return await inner.Handle(command, cancellationToken);
        }
        finally
        {
            audit.Action = previous;
        }
    }

    /// <summary>"CompleteTaskCommand" in Dsp.Workflow.Application → "workflow.complete-task".</summary>
    internal static string ActionName(Type command)
    {
        var name = command.Name.EndsWith("Command", StringComparison.Ordinal) ? command.Name[..^"Command".Length] : command.Name;
        var kebab = WordStart().Replace(name, "-$1").ToLowerInvariant();
        var module = ModuleServices.KeyFor(command);
        return string.IsNullOrEmpty(module) ? kebab : $"{module}.{kebab}";
    }

    [GeneratedRegex("(?<=[a-z0-9])([A-Z])")]
    private static partial Regex WordStart();
}
