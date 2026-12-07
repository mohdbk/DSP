using Dsp.Platform.Application.Security;
using Dsp.Platform.Application.Lists;
using System.Security.Cryptography;
using Dsp.Contracts.Access;
using Dsp.Documents.Domain.Documents;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Documents.Application.Documents;

public interface IDocumentRepository
{
    Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Document>> ListByApplicationAsync(Guid applicationId, CancellationToken cancellationToken);
    void Add(Document document);
    Task<ApplicationOwnership?> GetOwnershipAsync(Guid applicationId, CancellationToken cancellationToken);
    Task AddOwnershipIfMissingAsync(ApplicationOwnership ownership, CancellationToken cancellationToken);
}

public interface IFileStorage
{
    Task UploadAsync(string key, Stream content, long size, string contentType, CancellationToken cancellationToken);
    Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken);
}

public sealed record DocumentDto(Guid Id, Guid ApplicationId, string DocumentType, LocalizedText DocumentTypeName,
    string FileName, string ContentType, long Size, DateTimeOffset UploadedAt);

public sealed record DocumentContent(Stream Content, string ContentType, string FileName);

internal static class DocumentMapping
{
    public static DocumentDto ToDto(this Document d) =>
        new(d.Id, d.ApplicationId, d.DocumentType, d.DocumentTypeName, d.FileName, d.ContentType, d.Size, d.UploadedAt);
}

internal static class DocumentErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Documents.NotFound", $"Document '{id}' was not found.");

    public static readonly Error ApplicationNotOwned = Error.Forbidden("Documents.NotOwner", "You can only attach documents to your own applications.");
}

public sealed record UploadDocumentCommand(
    Guid ApplicationId, string DocumentType, LocalizedText DocumentTypeName,
    string FileName, string ContentType, long Size, Stream Content) : ICommand<DocumentDto>;

internal sealed class UploadDocumentHandler(
    IDocumentRepository repository, IFileStorage storage, IMalwareScanner scanner, ICurrentUser user, IOrganizationAccess organizations,
    IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<UploadDocumentCommand, DocumentDto>
{
    public async Task<Result<DocumentDto>> Handle(UploadDocumentCommand c, CancellationToken cancellationToken)
    {
        var valid = Document.Validate(c.FileName, c.ContentType, c.Size);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        // Ownership comes from ApplicationSubmitted events. The portal uploads right after submitting, so the event
        // may not have arrived yet: only reject when we positively know the application belongs to someone else.
        // An organisation's application: representatives authorised for the service may add documents.
        var ownership = await repository.GetOwnershipAsync(c.ApplicationId, cancellationToken);
        var allowed = ownership switch
        {
            null => true,
            { OrganizationId: { } org } => await organizations.CanActAsync(org, ownership.ServiceCode, cancellationToken),
            _ => ownership.OwnerId == user.UserId,
        };
        if (!allowed)
        {
            return DocumentErrors.ApplicationNotOwned;
        }

        await using var buffer = new MemoryStream();
        await c.Content.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;

        // Scanned before anything is stored: only a clean verdict passes (fail closed when ClamAV is down).
        if (MalwareErrors.For(await scanner.ScanAsync(buffer, c.FileName, cancellationToken)) is { } rejected)
        {
            return rejected;
        }

        buffer.Position = 0;
        var sha256 = Convert.ToHexString(await SHA256.HashDataAsync(buffer, cancellationToken));
        buffer.Position = 0;

        var document = Document.Create(c.ApplicationId, user.UserId, c.DocumentType.Trim(), c.DocumentTypeName,
            c.FileName, c.ContentType, buffer.Length, sha256, clock.GetUtcNow());

        await storage.UploadAsync(document.StorageKey, buffer, buffer.Length, document.ContentType, cancellationToken);
        repository.Add(document);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return document.ToDto();
    }
}

public sealed record ListApplicationDocumentsQuery(Guid ApplicationId) : IQuery<IReadOnlyList<DocumentDto>>;

internal sealed class ListApplicationDocumentsHandler(IDocumentRepository repository, ICurrentUser user, IAccessResolver access, IOrganizationAccess organizations)
    : IQueryHandler<ListApplicationDocumentsQuery, IReadOnlyList<DocumentDto>>
{
    public async Task<Result<IReadOnlyList<DocumentDto>>> Handle(ListApplicationDocumentsQuery query, CancellationToken cancellationToken)
    {
        var staffCanView = user.Kind == UserKind.Staff && (await access.GetCurrentAsync(cancellationToken)).Has(Permissions.Documents.View);
        var ownership = await repository.GetOwnershipAsync(query.ApplicationId, cancellationToken);
        var forOrganization = ownership is { OrganizationId: not null };
        var representative = user.Kind == UserKind.Citizen && forOrganization
            && (await organizations.RepresentedAsync(cancellationToken)).Contains(ownership!.OrganizationId!.Value);
        var documents = await repository.ListByApplicationAsync(query.ApplicationId, cancellationToken);
        return documents
            .Where(d => staffCanView || representative || (user.Kind == UserKind.Citizen && !forOrganization && d.OwnerId == user.UserId))
            .Select(d => d.ToDto())
            .ToList();
    }
}

internal static class DocumentAccess
{
    /// <summary>True when the application was made for an organisation the citizen currently represents.</summary>
    public static async Task<bool> RepresentsOwnerAsync(IDocumentRepository repository, IOrganizationAccess organizations, Guid applicationId, CancellationToken ct) =>
        await repository.GetOwnershipAsync(applicationId, ct) is { OrganizationId: { } org }
        && (await organizations.RepresentedAsync(ct)).Contains(org);
}

public sealed record GetDocumentContentQuery(Guid Id) : IQuery<DocumentContent>;

internal sealed class GetDocumentContentHandler(IDocumentRepository repository, IFileStorage storage, ICurrentUser user, IAccessResolver access, IOrganizationAccess organizations)
    : IQueryHandler<GetDocumentContentQuery, DocumentContent>
{
    public async Task<Result<DocumentContent>> Handle(GetDocumentContentQuery query, CancellationToken cancellationToken)
    {
        var document = await repository.GetAsync(query.Id, cancellationToken);
        var allowed = document is not null && (user.Kind == UserKind.Citizen
            ? await DocumentAccess.RepresentsOwnerAsync(repository, organizations, document.ApplicationId, cancellationToken)
              || (document.OwnerId == user.UserId && await repository.GetOwnershipAsync(document.ApplicationId, cancellationToken) is not { OrganizationId: not null })
            : (await access.GetCurrentAsync(cancellationToken)).Has(Permissions.Documents.View));
        if (!allowed)
        {
            return DocumentErrors.NotFound(query.Id);
        }

        var stream = await storage.OpenReadAsync(document!.StorageKey, cancellationToken);
        return new DocumentContent(stream, document.ContentType, document.FileName);
    }
}

/// <summary>Reaction to Applications.ApplicationSubmitted: remember the owner.</summary>
public sealed record RecordApplicationOwnerCommand(Guid ApplicationId, string OwnerId, Guid? OrganizationId = null, string? ServiceCode = null) : ICommand<Unit>;

internal sealed class RecordApplicationOwnerHandler(IDocumentRepository repository, IUnitOfWork unitOfWork)
    : ICommandHandler<RecordApplicationOwnerCommand, Unit>
{
    public async Task<Result<Unit>> Handle(RecordApplicationOwnerCommand command, CancellationToken cancellationToken)
    {
        await repository.AddOwnershipIfMissingAsync(new ApplicationOwnership(command.ApplicationId, command.OwnerId, command.OrganizationId, command.ServiceCode), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Sortable / filterable fields of an application's documents.</summary>
public static class DocumentLists
{
    public static readonly ListSpec<DocumentDto> Spec = new ListSpec<DocumentDto>()
        .Search((q, text) => q.Where(d => d.FileName.Contains(text, StringComparison.OrdinalIgnoreCase)
            || d.DocumentTypeName.Values.Values.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))))
        .Sort("uploadedAt", d => d.UploadedAt)
        .Sort("fileName", d => d.FileName)
        .Sort("size", d => d.Size)
        .DefaultSort("uploadedAt")
        .FilterIn("documentType", d => d.DocumentType)
        .FilterIn("contentType", d => d.ContentType)
        .Facet("documentType", d => d.DocumentType);
}
