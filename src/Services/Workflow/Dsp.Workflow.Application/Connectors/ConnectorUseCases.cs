using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Lists;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Domain.Connectors;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Application.Connectors;

public sealed record RestConnectorDto(string Code, LocalizedText Name, string BaseUrl, IReadOnlyDictionary<string, string> Headers, int TimeoutSeconds,
    bool IsActive, DateTimeOffset UpdatedAt, string UpdatedBy);

internal static class ConnectorMapping
{
    public static RestConnectorDto ToDto(this RestConnector c) => new(c.Id, c.Name, c.BaseUrl, c.Headers, c.TimeoutSeconds, c.IsActive, c.UpdatedAt, c.UpdatedBy);
}

public sealed record ListRestConnectorsQuery(ListRequest List) : IQuery<ListPage<RestConnectorDto>>;

internal sealed class ListRestConnectorsHandler(IRestConnectorRepository connectors, IListExecutor lists) : IQueryHandler<ListRestConnectorsQuery, ListPage<RestConnectorDto>>
{
    private static readonly ListSpec<RestConnectorDto> Spec = new ListSpec<RestConnectorDto>()
        .Search((q, text) => q.Where(c => c.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || c.BaseUrl.Contains(text, StringComparison.OrdinalIgnoreCase)
            || c.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("code", c => c.Code)
        .Sort("updatedAt", c => c.UpdatedAt)
        .DefaultSort("code")
        .FilterBool("isActive", c => c.IsActive)
        .Facet("isActive", c => c.IsActive);

    public async Task<Result<ListPage<RestConnectorDto>>> Handle(ListRestConnectorsQuery query, CancellationToken cancellationToken) =>
        await lists.ExecuteAsync((await connectors.ListAsync(cancellationToken)).Select(c => c.ToDto()).AsQueryable(), Spec, query.List, cancellationToken);
}

public sealed record SaveRestConnectorCommand(string Code, LocalizedText Name, string BaseUrl, IReadOnlyDictionary<string, string>? Headers, int TimeoutSeconds)
    : ICommand<RestConnectorDto>;

internal sealed class SaveRestConnectorHandler(IRestConnectorRepository connectors, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<SaveRestConnectorCommand, RestConnectorDto>
{
    public async Task<Result<RestConnectorDto>> Handle(SaveRestConnectorCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        RestConnector connector;
        if (await connectors.GetAsync(c.Code, cancellationToken) is { } existing)
        {
            var updated = existing.Update(c.Name, c.BaseUrl, c.Headers, c.TimeoutSeconds, user.UserId, now, languages.RequiredCodes);
            if (updated.IsFailure)
            {
                return updated.Error;
            }

            connector = existing;
        }
        else
        {
            var created = RestConnector.Create(c.Code, c.Name, c.BaseUrl, c.Headers, c.TimeoutSeconds, user.UserId, now, languages.RequiredCodes);
            if (created.IsFailure)
            {
                return created.Error;
            }

            connector = created.Value;
            connectors.Add(connector);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return connector.ToDto();
    }
}

public sealed record SetRestConnectorActiveCommand(string Code, bool Active) : ICommand<RestConnectorDto>;

internal sealed class SetRestConnectorActiveHandler(IRestConnectorRepository connectors, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<SetRestConnectorActiveCommand, RestConnectorDto>
{
    public async Task<Result<RestConnectorDto>> Handle(SetRestConnectorActiveCommand c, CancellationToken cancellationToken)
    {
        if (await connectors.GetAsync(c.Code, cancellationToken) is not { } connector)
        {
            return Error.NotFound("Workflow.ConnectorNotFound", $"Connector '{c.Code}' does not exist.");
        }

        connector.SetActive(c.Active, user.UserId, clock.GetUtcNow());
        await uow.SaveChangesAsync(cancellationToken);
        return connector.ToDto();
    }
}

public sealed record RestTestResultDto(int Status, bool Succeeded, string? Body, string? Error);

/// <summary>Tries a connector from the back office with a literal path (no placeholders), to check address and headers.</summary>
public sealed record TestRestConnectorCommand(string Code, RestMethod Method, string Path, string? Body) : ICommand<RestTestResultDto>;

internal sealed class TestRestConnectorHandler(IRestConnectorRepository connectors, IRestCaller caller) : ICommandHandler<TestRestConnectorCommand, RestTestResultDto>
{
    public async Task<Result<RestTestResultDto>> Handle(TestRestConnectorCommand c, CancellationToken cancellationToken)
    {
        if (await connectors.GetAsync(c.Code, cancellationToken) is not { } connector)
        {
            return Error.NotFound("Workflow.ConnectorNotFound", $"Connector '{c.Code}' does not exist.");
        }

        if (string.IsNullOrWhiteSpace(c.Path) || !c.Path.StartsWith('/') || c.Path.Contains("://", StringComparison.Ordinal))
        {
            return Error.Invalid("Workflow.InvalidPath", "path", Message.Of("connector.path", "Start the path with /, without a full address."));
        }

        var result = await caller.CallAsync(connector, c.Method, c.Path, c.Body, cancellationToken);
        return new RestTestResultDto(result.Status, result.IsSuccess, result.Body, result.Error);
    }
}
