using Dsp.Contracts.Access;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;
using Dsp.Workflow.Application.Connectors;
using Dsp.Workflow.Domain.Processes;

namespace Dsp.Workflow.Api.Endpoints;

/// <summary>Connections to external systems used by "rest" process steps (stored in the database, edited in the back office).</summary>
internal sealed class ConnectorEndpoints : IEndpointModule
{
    public sealed record ConnectorRequest(LocalizedText Name, string BaseUrl, IReadOnlyDictionary<string, string>? Headers, int TimeoutSeconds);

    public sealed record ActiveRequest(bool Active);

    public sealed record TestRequest(RestMethod Method, string Path, string? Body);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/workflow/connectors").WithTags("Connectors");

        group.MapGet("/", async (Dsp.Platform.Web.Lists.ListQuery list, IQueryHandler<ListRestConnectorsQuery, Dsp.Platform.Application.Lists.ListPage<RestConnectorDto>> h, CancellationToken ct) =>
                (await h.Handle(new ListRestConnectorsQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.View);

        group.MapPut("/{code}", async (string code, ConnectorRequest r, ICommandHandler<SaveRestConnectorCommand, RestConnectorDto> h, CancellationToken ct) =>
                (await h.Handle(new SaveRestConnectorCommand(code, r.Name, r.BaseUrl, r.Headers, r.TimeoutSeconds), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.ManageConnectors);

        group.MapPost("/{code}/active", async (string code, ActiveRequest r, ICommandHandler<SetRestConnectorActiveCommand, RestConnectorDto> h, CancellationToken ct) =>
                (await h.Handle(new SetRestConnectorActiveCommand(code, r.Active), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.ManageConnectors);

        group.MapPost("/{code}/test", async (string code, TestRequest r, ICommandHandler<TestRestConnectorCommand, RestTestResultDto> h, CancellationToken ct) =>
                (await h.Handle(new TestRestConnectorCommand(code, r.Method, r.Path, r.Body), ct)).ToHttp())
            .RequirePermission(Permissions.Workflows.ManageConnectors);
    }
}
