using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Documents.Application.Documents;
using Dsp.Documents.Domain.Documents;
using System.Text.Json;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;
using Microsoft.AspNetCore.Mvc;

namespace Dsp.Documents.Api.Endpoints;

internal sealed class DocumentEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/documents").WithTags("Documents");

        group.MapPost("/", async (
                [FromForm] Guid applicationId,
                [FromForm] string documentType,
                [FromForm] string? documentTypeName, // JSON map, e.g. {"ar":"نسخة جواز السفر","en":"Passport copy"}
                IFormFile file,
                ICommandHandler<UploadDocumentCommand, DocumentDto> handler,
                CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                LocalizedText name;
                try
                {
                    name = string.IsNullOrWhiteSpace(documentTypeName) ? LocalizedText.Empty : JsonSerializer.Deserialize<LocalizedText>(documentTypeName)!;
                }
                catch (JsonException)
                {
                    return TypedResults.Problem("documentTypeName must be a JSON object of language → text.", statusCode: StatusCodes.Status400BadRequest);
                }

                var command = new UploadDocumentCommand(applicationId, documentType, name,
                    file.FileName, file.ContentType, file.Length, stream);
                return (await handler.Handle(command, ct)).ToHttp(d => TypedResults.Created($"/api/documents/{d.Id}", d));
            })
            .RequireAuthorization(DspPolicies.Citizen)
            .DisableAntiforgery() // bearer-token API, no cookies → no CSRF surface
            .WithMetadata(new RequestSizeLimitAttribute(Document.MaxSizeBytes + 64 * 1024));

        group.MapGet("/by-application/{applicationId:guid}", (Guid applicationId, ListQuery list, IListExecutor lists,
                IQueryHandler<ListApplicationDocumentsQuery, IReadOnlyList<DocumentDto>> handler, CancellationToken ct) =>
                handler.Handle(new ListApplicationDocumentsQuery(applicationId), ct).ToListHttpAsync(DocumentLists.Spec, list, lists, ct))
            .RequireAuthorization(DspPolicies.Authenticated);

        group.MapGet("/{id:guid}/content", async (Guid id, IQueryHandler<GetDocumentContentQuery, DocumentContent> handler, CancellationToken ct) =>
                (await handler.Handle(new GetDocumentContentQuery(id), ct))
                    .ToHttp(c => TypedResults.File(c.Content, c.ContentType, c.FileName)))
            .RequireAuthorization(DspPolicies.Authenticated);
    }
}
