using Dsp.Platform.Application.Lists;
using Dsp.Platform.Web.Lists;
using Dsp.Contracts.Access;
using Dsp.Documents.Application.Certificates;
using Dsp.Documents.Domain.Certificates;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Web.Auth;
using Dsp.Platform.Web.Endpoints;

namespace Dsp.Documents.Api.Endpoints;

/// <summary>Certificates: public verification, the citizen's certificates, staff search/revoke, and layouts (back office).</summary>
internal sealed class CertificateEndpoints : IEndpointModule
{
    public sealed record TemplateRequest(LocalizedText Name, string Html, PageOrientation Orientation);

    public sealed record ActiveRequest(bool Active);

    public sealed record RevokeRequest(string Reason);

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var certificates = app.MapGroup("/api/documents/certificates").WithTags("Certificates");

        // Public: what a QR code on a printed certificate opens. Rate-limited at the gateway.
        certificates.MapGet("/verify/{code}", async (string code, IQueryHandler<VerifyCertificateQuery, CertificateVerificationDto> h, CancellationToken ct) =>
                (await h.Handle(new VerifyCertificateQuery(code), ct)).ToHttp())
            .AllowAnonymous();

        certificates.MapGet("/mine", async (ListQuery list, IQueryHandler<MyCertificatesQuery, ListPage<CertificateDto>> h, CancellationToken ct) =>
                (await h.Handle(new MyCertificatesQuery(list.Request), ct)).ToHttp())
            .RequireAuthorization(DspPolicies.Citizen);

        certificates.MapGet("/{id:guid}/pdf", async (Guid id, IQueryHandler<GetCertificatePdfQuery, PdfFile> h, CancellationToken ct) =>
                (await h.Handle(new GetCertificatePdfQuery(id), ct)).ToHttp(f => TypedResults.File(f.Content, "application/pdf", f.FileName)))
            .RequireAuthorization(DspPolicies.Authenticated);

        var admin = app.MapGroup("/api/documents/admin").WithTags("Certificates (admin)");

        admin.MapGet("/certificates", async (ListQuery list, IQueryHandler<SearchCertificatesQuery, ListPage<CertificateDto>> h, CancellationToken ct) =>
                (await h.Handle(new SearchCertificatesQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Documents.View);

        admin.MapPost("/certificates/{id:guid}/revoke", async (Guid id, RevokeRequest r, ICommandHandler<RevokeCertificateCommand, CertificateDto> h, CancellationToken ct) =>
                (await h.Handle(new RevokeCertificateCommand(id, r.Reason), ct)).ToHttp())
            .RequirePermission(Permissions.Documents.ManageCertificates);

        admin.MapGet("/certificate-templates", async (ListQuery list, IQueryHandler<ListCertificateTemplatesQuery, ListPage<CertificateTemplateDto>> h, CancellationToken ct) =>
                (await h.Handle(new ListCertificateTemplatesQuery(list.Request), ct)).ToHttp())
            .RequirePermission(Permissions.Documents.View);

        admin.MapPut("/certificate-templates/{code}", async (string code, TemplateRequest r, ICommandHandler<SaveCertificateTemplateCommand, CertificateTemplateDto> h, CancellationToken ct) =>
                (await h.Handle(new SaveCertificateTemplateCommand(code, r.Name, r.Html, r.Orientation), ct)).ToHttp())
            .RequirePermission(Permissions.Documents.ManageCertificates);

        admin.MapPost("/certificate-templates/{code}/active", async (string code, ActiveRequest r, ICommandHandler<SetCertificateTemplateActiveCommand, CertificateTemplateDto> h, CancellationToken ct) =>
                (await h.Handle(new SetCertificateTemplateActiveCommand(code, r.Active), ct)).ToHttp())
            .RequirePermission(Permissions.Documents.ManageCertificates);

        admin.MapPost("/certificate-templates/preview", async (TemplateRequest r, ICommandHandler<PreviewCertificateCommand, PdfFile> h, CancellationToken ct) =>
                (await h.Handle(new PreviewCertificateCommand(r.Name, r.Html, r.Orientation), ct)).ToHttp(f => TypedResults.File(f.Content, "application/pdf", f.FileName)))
            .RequirePermission(Permissions.Documents.ManageCertificates);
    }
}
