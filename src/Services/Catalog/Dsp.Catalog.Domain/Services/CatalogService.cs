using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Domain.Text;

namespace Dsp.Catalog.Domain.Services;

/// <summary>
/// A government e-service. Its definition lives in immutable, versioned JSON documents (<see cref="ServiceVersion"/>);
/// the aggregate also carries a <b>projection of the current published version</b> (name, topic, fees, search text…)
/// so listing and search never parse documents.
/// </summary>
public sealed class CatalogService : AggregateRoot<Guid>
{
    private readonly List<ServiceVersion> _versions = [];

    private CatalogService() { } // EF Core

    public string Code { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public int? PublishedVersion { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    // ---- Projection of the current published version (or the first draft until something is published) ----
    public LocalizedText Name { get; private set; } = null!;
    public LocalizedText Summary { get; private set; } = null!;
    public string Topic { get; private set; } = null!;
    public string Audiences { get; private set; } = string.Empty; // "|individuals|businesses|" for simple LIKE filtering
    public FeeType FeeType { get; private set; }
    public decimal FeeAmount { get; private set; }
    /// <summary>ISO 4217 code of the fee; empty for the default currency.</summary>
    public string Currency { get; private set; } = string.Empty;
    public bool IsMostRequested { get; private set; }
    public string? Icon { get; private set; }
    public ApplicationMode ApplicationMode { get; private set; }
    public string SearchText { get; private set; } = string.Empty;
    public DateTimeOffset? PublishedAt { get; private set; }

    /// <summary>
    /// Hidden services ("visibility": "hidden") can be applied for but never appear in the catalogue, search or topic counts —
    /// e.g. entity registration, started from the citizen's profile.
    /// </summary>
    public bool IsHidden { get; private set; }

    public IReadOnlyList<ServiceVersion> Versions => _versions;
    public ServiceVersion? Draft => _versions.SingleOrDefault(v => v.State == VersionState.Draft);
    public ServiceVersion? Published => _versions.SingleOrDefault(v => v.State == VersionState.Published);
    public bool IsPubliclyVisible => IsActive && PublishedVersion is not null;

    public static CatalogService Create(ServiceDocument document, string actor, DateTimeOffset now)
    {
        var service = new CatalogService
        {
            Id = Guid.CreateVersion7(),
            Code = document.Header.Code,
            Slug = document.Header.Slug,
            IsActive = true,
        };
        service._versions.Add(ServiceVersion.NewDraft(service.Id, 1, document, actor, now));
        service.Project(document);
        service.Touch(actor, now);
        return service;
    }

    /// <summary>Creates the next draft version, or replaces the content of the existing draft.</summary>
    public Result SaveDraft(ServiceDocument document, string actor, DateTimeOffset now)
    {
        if (PublishedVersion is not null && document.Header.Code != Code)
        {
            return Error.Validation("Catalog.CodeImmutable", "The service code cannot change after the service has been published.",
                new Dictionary<string, string[]> { ["code"] = ["The service code cannot change after publishing."] });
        }

        if (Draft is { } draft)
        {
            draft.Replace(document, actor, now);
        }
        else
        {
            _versions.Add(ServiceVersion.NewDraft(Id, _versions.Max(v => v.Version) + 1, document, actor, now));
        }

        Code = document.Header.Code;
        Slug = PublishedVersion is null ? document.Header.Slug : Slug;
        if (PublishedVersion is null)
        {
            Project(document); // nothing published yet: show the draft's name in the back office
        }

        Touch(actor, now);
        return Result.Success();
    }

    public Result DiscardDraft(string actor, DateTimeOffset now)
    {
        if (Draft is not { } draft)
        {
            return CatalogErrors.NoDraft;
        }

        if (PublishedVersion is null)
        {
            return Error.Conflict("Catalog.CannotDiscardOnlyVersion", "The first draft of an unpublished service cannot be discarded.");
        }

        _versions.Remove(draft);
        Touch(actor, now);
        return Result.Success();
    }

    public Result Publish(string actor, DateTimeOffset now)
    {
        if (Draft is not { } draft)
        {
            return CatalogErrors.NoDraft;
        }

        Published?.Retire();
        draft.Publish(actor, now);

        PublishedVersion = draft.Version;
        PublishedAt = now;
        Slug = draft.Document.Header.Slug;
        Project(draft.Document);
        Touch(actor, now);
        Raise(new ServicePublishedDomainEvent(Id, draft.Version, now));
        return Result.Success();
    }

    public void Activate(string actor, DateTimeOffset now)
    {
        IsActive = true;
        Touch(actor, now);
    }

    public void Deactivate(string actor, DateTimeOffset now)
    {
        IsActive = false;
        Touch(actor, now);
    }

    private void Project(ServiceDocument document)
    {
        var h = document.Header;
        Name = h.Name;
        Summary = h.Summary;
        Topic = h.Topic;
        Audiences = h.Audiences.Count == 0 ? string.Empty : $"|{string.Join('|', h.Audiences)}|";
        FeeType = h.FeeType;
        FeeAmount = h.FeeAmount;
        Currency = h.Currency;
        IsMostRequested = h.IsMostRequested;
        Icon = h.Icon;
        ApplicationMode = h.ApplicationMode;
        SearchText = SearchNormalizer.Normalize(string.Join(' ', document.SearchableText().Append(h.Code)));
        IsHidden = h.IsHidden;
    }

    private void Touch(string actor, DateTimeOffset now)
    {
        UpdatedAt = now;
        UpdatedBy = actor;
    }
}

public enum VersionState
{
    Draft,
    Published,
    Retired,
}

/// <summary>One immutable revision of a service's JSON document (mutable only while it is a draft).</summary>
public sealed class ServiceVersion
{
    private ServiceVersion() { } // EF Core

    public Guid ServiceId { get; private set; }
    public int Version { get; private set; }
    public VersionState State { get; private set; }
    public ServiceDocument Document { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public string CreatedBy { get; private set; } = null!;
    public DateTimeOffset? PublishedAt { get; private set; }
    public string? PublishedBy { get; private set; }

    internal static ServiceVersion NewDraft(Guid serviceId, int version, ServiceDocument document, string actor, DateTimeOffset now) => new()
    {
        ServiceId = serviceId,
        Version = version,
        State = VersionState.Draft,
        Document = document,
        CreatedAt = now,
        CreatedBy = actor,
    };

    internal void Replace(ServiceDocument document, string actor, DateTimeOffset now) =>
        (Document, CreatedAt, CreatedBy) = (document, now, actor);

    internal void Publish(string actor, DateTimeOffset now) =>
        (State, PublishedAt, PublishedBy) = (VersionState.Published, now, actor);

    internal void Retire() => State = VersionState.Retired;
}

public sealed record ServicePublishedDomainEvent(Guid ServiceId, int Version, DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);

public static class CatalogErrors
{
    public static readonly Error NoDraft = Error.Conflict("Catalog.NoDraft", "There is no draft to publish or discard.");

    public static Error NotFound(string key) => Error.NotFound("Catalog.ServiceNotFound", $"Service '{key}' was not found.");

    public static Error VersionNotFound(int version) => Error.NotFound("Catalog.VersionNotFound", $"Version {version} was not found.");

    public static Error DuplicateCode(string code) => Error.Conflict("Catalog.DuplicateCode", $"A service with code '{code}' already exists.");

    public static Error DuplicateSlug(string slug) => Error.Conflict("Catalog.DuplicateSlug", $"A service with slug '{slug}' already exists.");

    public static Error UnknownTopic(string topic) => Error.Validation("Catalog.UnknownTopic", $"Topic '{topic}' does not exist.",
        new Dictionary<string, string[]> { ["topic"] = [$"Topic '{topic}' does not exist."] });
}
