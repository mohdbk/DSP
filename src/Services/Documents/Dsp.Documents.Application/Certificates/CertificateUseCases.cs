using Dsp.Platform.Application.Lists;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Dsp.Contracts.Access;
using Dsp.Contracts.Documents;
using Dsp.Documents.Application.Documents;
using Dsp.Documents.Domain.Certificates;
using Dsp.Documents.Domain.Documents;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Documents.Application.Certificates;

public sealed record CertificateTemplateDto(string Code, LocalizedText Name, string Html, PageOrientation Orientation, int Version, bool IsActive,
    DateTimeOffset UpdatedAt, string UpdatedBy);

public sealed record CertificateDto(Guid Id, string Number, LocalizedText Title, LocalizedText HolderName, string TemplateCode, int TemplateVersion,
    Guid? ApplicationId, Guid? RegistryItemId, DateTimeOffset IssuedAt, DateTimeOffset? ExpiresAt, CertificateStatus Status, string? StatusReason,
    DateTimeOffset? StatusChangedAt, string VerificationCode);

/// <summary>What the public verification page shows: enough to confirm a certificate, nothing more.</summary>
public sealed record CertificateVerificationDto(string Number, LocalizedText Title, LocalizedText HolderName, DateTimeOffset IssuedAt,
    DateTimeOffset? ExpiresAt, CertificateStatus Status, DateTimeOffset? StatusChangedAt);

public sealed record PdfFile(byte[] Content, string FileName);

internal static class CertificateMapping
{
    public static CertificateTemplateDto ToDto(this CertificateTemplate t) => new(t.Id, t.Name, t.Html, t.Orientation, t.Version, t.IsActive, t.UpdatedAt, t.UpdatedBy);

    public static CertificateDto ToDto(this Certificate c, DateTimeOffset now) => new(c.Id, c.Number, c.Title, c.HolderName, c.TemplateCode, c.TemplateVersion,
        c.ApplicationId, c.RegistryItemId, c.IssuedAt, c.ExpiresAt, c.EffectiveStatus(now), c.StatusReason, c.StatusChangedAt, c.VerificationCode);
}

internal static class CertificateErrors
{
    public static Error NotFound => Error.NotFound("Certificates.NotFound", "The certificate was not found.");
    public static Error TemplateNotFound(string code) => Error.NotFound("Certificates.TemplateNotFound", $"Certificate layout '{code}' does not exist.");
}

/// <summary>Sample data for previews: every root the layouts can use.</summary>
public static class CertificateSamples
{
    public static JsonObject Data(DateTimeOffset now) => new()
    {
        ["certificate"] = new JsonObject
        {
            ["number"] = "CRT-2026-000123", ["verificationCode"] = "SAMPLE7K2Q9X", ["issuedAt"] = now.ToString("O"),
            ["holderName"] = new JsonObject { ["en"] = "Gulf Trading LLC", ["ar"] = "الخليج للتجارة ذ.م.م" },
        },
        ["application"] = new JsonObject
        {
            ["referenceNumber"] = "DSP-2026-000123",
            ["serviceName"] = new JsonObject { ["en"] = "Sample service", ["ar"] = "خدمة تجريبية" },
            ["applicantName"] = new JsonObject { ["en"] = "Sara Ahmed", ["ar"] = "سارة أحمد" },
            ["organizationName"] = new JsonObject { ["en"] = "Gulf Trading LLC", ["ar"] = "الخليج للتجارة ذ.م.م" },
        },
        ["data"] = new JsonObject { ["example"] = "Form values appear under data, e.g. {{data.student.fullName}}" },
        ["item"] = new JsonObject
        {
            ["number"] = "TL-2026-000045",
            ["typeName"] = new JsonObject { ["en"] = "Trade licence", ["ar"] = "رخصة تجارية" },
            ["issuedAt"] = now.ToString("O"),
            ["expiresAt"] = now.AddYears(1).ToString("O"),
            ["holderName"] = new JsonObject { ["en"] = "Gulf Trading LLC", ["ar"] = "الخليج للتجارة ذ.م.م" },
        },
    };
}

// ---------- Issuing ----------

public sealed record IssueCertificateCommand(IssueCertificate Request) : ICommand<Unit>;

internal sealed class IssueCertificateHandler(
    ICertificateRepository certificates, ICertificateTemplateRepository templates, IDocumentRepository documents, IFileStorage storage,
    IPdfRenderer pdf, IQrCodes qr, CertificateOptions options, IEventBus bus, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<IssueCertificateCommand, Unit>
{
    public async Task<Result<Unit>> Handle(IssueCertificateCommand command, CancellationToken cancellationToken)
    {
        var r = command.Request;
        if (await certificates.ExistsForCommandAsync(r.CommandId, cancellationToken))
        {
            return Unit.Value; // redelivered
        }

        // A missing or inactive layout is a configuration error: fail loudly so the message lands in the error queue
        // and can be replayed once the layout is fixed, instead of silently issuing nothing.
        var template = await templates.GetAsync(r.TemplateCode, cancellationToken);
        if (template is not { IsActive: true })
        {
            throw new InvalidOperationException($"Certificate layout '{r.TemplateCode}' does not exist or is inactive.");
        }

        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7();
        var number = await certificates.NextNumberAsync(now.Year, cancellationToken);
        var code = Certificate.NewVerificationCode();
        var verifyUrl = $"{options.VerifyBaseUrl.TrimEnd('/')}/{code}";

        var data = (JsonNode.Parse(string.IsNullOrWhiteSpace(r.Data) ? "{}" : r.Data) as JsonObject) ?? [];
        data["certificate"] = new JsonObject
        {
            ["number"] = number,
            ["verificationCode"] = code,
            ["issuedAt"] = now.ToString("O"),
            ["title"] = JsonNode.Parse(template.Name.ToJson()),
            ["holderName"] = JsonNode.Parse(LocalizedText.From(r.HolderName ?? new Dictionary<string, string>()).ToJson()),
        };
        var html = TemplateRenderer.Render(template.Html, data, qr.Svg(verifyUrl), verifyUrl);
        var bytes = await pdf.RenderAsync(html, template.Orientation, cancellationToken);
        var sha = Convert.ToHexString(SHA256.HashData(bytes));

        // An application's certificate is also one of its documents, so the applicant and officers see it with the rest.
        string storageKey;
        if (r.ApplicationId is { } applicationId)
        {
            var owner = r.OwnerUserId ?? (await documents.GetOwnershipAsync(applicationId, cancellationToken))?.OwnerId ?? "system";
            var document = Document.Create(applicationId, owner, "certificate", template.Name, $"{number}.pdf", "application/pdf", bytes.Length, sha, now);
            documents.Add(document);
            storageKey = document.StorageKey;
        }
        else
        {
            storageKey = $"certificates/{id:N}.pdf";
        }

        await using (var stream = new MemoryStream(bytes))
        {
            await storage.UploadAsync(storageKey, stream, bytes.Length, "application/pdf", cancellationToken);
        }

        // A renewal or amendment replaces the record's earlier certificates.
        if (r.RegistryItemId is { } itemId)
        {
            foreach (var earlier in await certificates.ListForItemAsync(itemId, cancellationToken))
            {
                earlier.SetStatus(CertificateStatus.Superseded, number, now);
            }
        }

        var certificate = Certificate.Issue(id, r.CommandId, number, code, template, LocalizedText.From(r.HolderName ?? new Dictionary<string, string>()),
            r.ApplicationId, r.RegistryItemId, r.OwnerUserId, r.OrganizationId, data.ToJsonString(), html, storageKey, r.ExpiresAt, now);
        certificates.Add(certificate);
        await bus.PublishAsync(new CertificateIssued(id, number, template.Id, r.ApplicationId, r.RegistryItemId, now), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Certificates follow their registry record: suspended, resumed, revoked/cancelled, expired.</summary>
public sealed record ApplyRecordChangeCommand(Guid RegistryItemId, string Action, string Status, DateTimeOffset At) : ICommand<Unit>;

internal sealed class ApplyRecordChangeHandler(ICertificateRepository certificates, IUnitOfWork uow) : ICommandHandler<ApplyRecordChangeCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ApplyRecordChangeCommand c, CancellationToken cancellationToken)
    {
        CertificateStatus? status = c.Status switch
        {
            "Suspended" => CertificateStatus.Suspended,
            "Active" => CertificateStatus.Valid,
            "Revoked" or "Cancelled" => CertificateStatus.Revoked,
            "Expired" => CertificateStatus.Expired,
            _ => null,
        };
        if (status is null || c.Action is "Renewed" or "Amended") // a renewal/amendment issues a new certificate instead
        {
            return Unit.Value;
        }

        foreach (var certificate in await certificates.ListForItemAsync(c.RegistryItemId, cancellationToken))
        {
            certificate.SetStatus(status.Value, $"Record {c.Action.ToLowerInvariant()}", c.At);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

// ---------- Public verification, citizens, staff ----------

public sealed record VerifyCertificateQuery(string Code) : IQuery<CertificateVerificationDto>;

internal sealed class VerifyCertificateHandler(ICertificateRepository certificates, TimeProvider clock) : IQueryHandler<VerifyCertificateQuery, CertificateVerificationDto>
{
    public async Task<Result<CertificateVerificationDto>> Handle(VerifyCertificateQuery q, CancellationToken cancellationToken)
    {
        var code = (q.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (code.Length != 12 || await certificates.GetByVerificationCodeAsync(code, cancellationToken) is not { } c)
        {
            return CertificateErrors.NotFound;
        }

        return new CertificateVerificationDto(c.Number, c.Title, c.HolderName, c.IssuedAt, c.ExpiresAt, c.EffectiveStatus(clock.GetUtcNow()), c.StatusChangedAt);
    }
}

/// <summary>Sortable / filterable fields of certificate lists.</summary>
public static class CertificateLists
{
    public static ListSpec<Certificate> Spec(DateTimeOffset now) => new ListSpec<Certificate>()
        .Search((q, text) =>
        {
            var term = text.Trim().ToUpperInvariant();
            return q.Where(c => c.Number.Contains(term) || c.VerificationCode == term);
        })
        .Sort("issuedAt", c => c.IssuedAt)
        .Sort("number", c => c.Number)
        .Sort("expiresAt", c => c.ExpiresAt ?? DateTimeOffset.MaxValue)
        .DefaultSort("-issuedAt")
        // Status as shown: a valid certificate past its expiry counts as Expired (its stored status stays Valid).
        .Filter("status", (q, values) =>
        {
            var wanted = values.Select(v => Enum.TryParse<CertificateStatus>(v, true, out var st) ? st : (CertificateStatus?)null).OfType<CertificateStatus>().ToHashSet();
            var wantValid = wanted.Contains(CertificateStatus.Valid);
            var wantExpired = wanted.Contains(CertificateStatus.Expired);
            var others = wanted.Where(w => w is not (CertificateStatus.Valid or CertificateStatus.Expired)).ToList();
            return q.Where(c => (wantValid && c.Status == CertificateStatus.Valid && (c.ExpiresAt == null || c.ExpiresAt > now))
                || (wantExpired && c.Status == CertificateStatus.Valid && c.ExpiresAt != null && c.ExpiresAt <= now)
                || others.Contains(c.Status));
        })
        .FilterIn("templateCode", c => c.TemplateCode)
        .Filter("applicationId", (q, values) =>
        {
            var ids = values.Select(v => Guid.TryParse(v, out var id) ? id : Guid.Empty).ToList();
            return q.Where(c => c.ApplicationId != null && ids.Contains(c.ApplicationId.Value));
        })
        .Filter("itemId", (q, values) =>
        {
            var ids = values.Select(v => Guid.TryParse(v, out var id) ? id : Guid.Empty).ToList();
            return q.Where(c => c.RegistryItemId != null && ids.Contains(c.RegistryItemId.Value));
        })
        .RangeDate("issuedAt", c => c.IssuedAt)
        .Facet("status", c => c.Status == CertificateStatus.Valid && c.ExpiresAt != null && c.ExpiresAt <= now ? CertificateStatus.Expired : c.Status)
        .Facet("templateCode", c => c.TemplateCode);
}

public sealed record MyCertificatesQuery(ListRequest List) : IQuery<ListPage<CertificateDto>>;

internal sealed class MyCertificatesHandler(ICertificateRepository certificates, ICurrentUser user, IOrganizationAccess organizations, IListExecutor lists, TimeProvider clock)
    : IQueryHandler<MyCertificatesQuery, ListPage<CertificateDto>>
{
    public async Task<Result<ListPage<CertificateDto>>> Handle(MyCertificatesQuery q, CancellationToken cancellationToken)
    {
        var orgs = await organizations.RepresentedAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var page = await lists.ExecuteAsync(certificates.QueryForOwner(user.UserId, [.. orgs]), CertificateLists.Spec(now), q.List, cancellationToken);
        return page.IsFailure ? page.Error : page.Value.Map(c => c.ToDto(now));
    }
}

public sealed record GetCertificatePdfQuery(Guid Id) : IQuery<PdfFile>;

internal sealed class GetCertificatePdfHandler(ICertificateRepository certificates, IFileStorage storage, ICurrentUser user, IAccessResolver access, IOrganizationAccess organizations)
    : IQueryHandler<GetCertificatePdfQuery, PdfFile>
{
    public async Task<Result<PdfFile>> Handle(GetCertificatePdfQuery q, CancellationToken cancellationToken)
    {
        if (await certificates.GetAsync(q.Id, cancellationToken) is not { } c)
        {
            return CertificateErrors.NotFound;
        }

        var allowed = user.Kind == UserKind.Staff
            ? (await access.GetCurrentAsync(cancellationToken)).Has(Permissions.Documents.View)
            : c.OrganizationId is { } org ? (await organizations.RepresentedAsync(cancellationToken)).Contains(org) : c.OwnerUserId == user.UserId;
        if (!allowed)
        {
            return CertificateErrors.NotFound;
        }

        await using var stream = await storage.OpenReadAsync(c.StorageKey, cancellationToken);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return new PdfFile(buffer.ToArray(), $"{c.Number}.pdf");
    }
}

public sealed record SearchCertificatesQuery(ListRequest List) : IQuery<ListPage<CertificateDto>>;

internal sealed class SearchCertificatesHandler(ICertificateRepository certificates, IListExecutor lists, TimeProvider clock) : IQueryHandler<SearchCertificatesQuery, ListPage<CertificateDto>>
{
    public async Task<Result<ListPage<CertificateDto>>> Handle(SearchCertificatesQuery q, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var page = await lists.ExecuteAsync(certificates.Query(), CertificateLists.Spec(now), q.List, cancellationToken);
        return page.IsFailure ? page.Error : page.Value.Map(c => c.ToDto(now));
    }
}

public sealed record RevokeCertificateCommand(Guid Id, string Reason) : ICommand<CertificateDto>;

internal sealed class RevokeCertificateHandler(ICertificateRepository certificates, IUnitOfWork uow, TimeProvider clock) : ICommandHandler<RevokeCertificateCommand, CertificateDto>
{
    public async Task<Result<CertificateDto>> Handle(RevokeCertificateCommand c, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(c.Reason))
        {
            return Error.Invalid("Certificates.ReasonRequired", "reason", Message.Of("certificate.reason", "Give the reason for revoking."));
        }

        if (await certificates.GetAsync(c.Id, cancellationToken) is not { } certificate)
        {
            return CertificateErrors.NotFound;
        }

        var now = clock.GetUtcNow();
        var changed = certificate.SetStatus(CertificateStatus.Revoked, c.Reason, now);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return certificate.ToDto(now);
    }
}

// ---------- Layouts ----------

public sealed record ListCertificateTemplatesQuery(ListRequest List) : IQuery<ListPage<CertificateTemplateDto>>;

internal sealed class ListCertificateTemplatesHandler(ICertificateTemplateRepository templates, IListExecutor lists) : IQueryHandler<ListCertificateTemplatesQuery, ListPage<CertificateTemplateDto>>
{
    private static readonly ListSpec<CertificateTemplateDto> Spec = new ListSpec<CertificateTemplateDto>()
        .Search((q, text) => q.Where(t => t.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || t.Name.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("code", t => t.Code)
        .Sort("name", t => RequestLanguage.Pick(t.Name))
        .Sort("updatedAt", t => t.UpdatedAt)
        .DefaultSort("code")
        .FilterBool("isActive", t => t.IsActive)
        .FilterEnum("orientation", (CertificateTemplateDto t) => t.Orientation)
        .Facet("isActive", t => t.IsActive);

    public async Task<Result<ListPage<CertificateTemplateDto>>> Handle(ListCertificateTemplatesQuery q, CancellationToken cancellationToken) =>
        await lists.ExecuteAsync((await templates.ListAsync(cancellationToken)).Select(t => t.ToDto()).AsQueryable(), Spec, q.List, cancellationToken);
}

public sealed record SaveCertificateTemplateCommand(string Code, LocalizedText Name, string Html, PageOrientation Orientation) : ICommand<CertificateTemplateDto>;

internal sealed class SaveCertificateTemplateHandler(ICertificateTemplateRepository templates, ICurrentUser user, IUnitOfWork uow, TimeProvider clock, LanguageSettings languages)
    : ICommandHandler<SaveCertificateTemplateCommand, CertificateTemplateDto>
{
    public async Task<Result<CertificateTemplateDto>> Handle(SaveCertificateTemplateCommand c, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        CertificateTemplate template;
        if (await templates.GetAsync(c.Code, cancellationToken) is { } existing)
        {
            var updated = existing.Update(c.Name, c.Html, c.Orientation, user.UserId, now, languages.RequiredCodes);
            if (updated.IsFailure)
            {
                return updated.Error;
            }

            template = existing;
        }
        else
        {
            var created = CertificateTemplate.Create(c.Code, c.Name, c.Html, c.Orientation, user.UserId, now, languages.RequiredCodes);
            if (created.IsFailure)
            {
                return created.Error;
            }

            template = created.Value;
            templates.Add(template);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return template.ToDto();
    }
}

public sealed record SetCertificateTemplateActiveCommand(string Code, bool Active) : ICommand<CertificateTemplateDto>;

internal sealed class SetCertificateTemplateActiveHandler(ICertificateTemplateRepository templates, ICurrentUser user, IUnitOfWork uow, TimeProvider clock)
    : ICommandHandler<SetCertificateTemplateActiveCommand, CertificateTemplateDto>
{
    public async Task<Result<CertificateTemplateDto>> Handle(SetCertificateTemplateActiveCommand c, CancellationToken cancellationToken)
    {
        if (await templates.GetAsync(c.Code, cancellationToken) is not { } template)
        {
            return CertificateErrors.TemplateNotFound(c.Code);
        }

        template.SetActive(c.Active, user.UserId, clock.GetUtcNow());
        await uow.SaveChangesAsync(cancellationToken);
        return template.ToDto();
    }
}

/// <summary>Renders an unsaved layout with sample data, so designers see the result before saving.</summary>
public sealed record PreviewCertificateCommand(LocalizedText Name, string Html, PageOrientation Orientation) : ICommand<PdfFile>;

internal sealed class PreviewCertificateHandler(IPdfRenderer pdf, IQrCodes qr, CertificateOptions options, ICurrentUser user, TimeProvider clock)
    : ICommandHandler<PreviewCertificateCommand, PdfFile>
{
    public async Task<Result<PdfFile>> Handle(PreviewCertificateCommand c, CancellationToken cancellationToken)
    {
        // Validates exactly like saving (no scripts or external resources reach the renderer).
        var probe = CertificateTemplate.Create("preview", c.Name ?? LocalizedText.Of(("en", "Preview")), c.Html, c.Orientation, user.UserId, clock.GetUtcNow());
        if (probe.IsFailure)
        {
            return probe.Error;
        }

        var verifyUrl = $"{options.VerifyBaseUrl.TrimEnd('/')}/SAMPLE7K2Q9X";
        var html = TemplateRenderer.Render(c.Html, CertificateSamples.Data(clock.GetUtcNow()), qr.Svg(verifyUrl), verifyUrl);
        return new PdfFile(await pdf.RenderAsync(html, c.Orientation, cancellationToken), "preview.pdf");
    }
}
