using Dsp.Platform.Domain.Localization;

namespace Dsp.Platform.Application.Abstractions;

/// <summary>Commits all changes of the current use case atomically (domain events and outbox messages included).</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Publishes integration events to other services. Implementations must be transactional (outbox):
/// messages are only sent if <see cref="IUnitOfWork.SaveChangesAsync"/> succeeds.
/// </summary>
public interface IEventBus
{
    Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : class;
}

public enum UserKind
{
    Anonymous,
    Citizen,
    Staff,
}

/// <summary>The authenticated caller, independent of the identity provider (IdentityServer for citizens, AD FS for staff).</summary>
/// <summary>
/// What organisations the signed-in citizen represents (answered by the Registry module with their own credentials).
/// Modules use it so an organisation's other representatives can follow, and where authorised act on, applications,
/// documents and payments made on its behalf. Results are cached for the request.
/// </summary>
public interface IOrganizationAccess
{
    /// <summary>Organisations the citizen currently represents (active, not frozen or expired). Empty for staff.</summary>
    Task<IReadOnlySet<Guid>> RepresentedAsync(CancellationToken cancellationToken);

    /// <summary>Whether the citizen may act for the organisation for this service (organisation active, authorised for the service).</summary>
    Task<bool> CanActAsync(Guid organizationId, string? serviceCode, CancellationToken cancellationToken);
}

/// <summary>
/// Reference lists (Reference module): a list's active items, used to validate "x-dsp-list" form fields and the reasons
/// officers pick for a decision.
/// </summary>
public interface IReferenceLists
{
    /// <summary>Active item codes of the list; null when the list does not exist.</summary>
    Task<IReadOnlySet<string>?> ActiveCodesAsync(string listCode, CancellationToken cancellationToken);

    /// <summary>Active items of the list (code and label per language), in list order; null when the list does not exist.</summary>
    Task<IReadOnlyList<ReferenceListItem>?> ActiveItemsAsync(string listCode, CancellationToken cancellationToken);
}

/// <summary>
/// The currencies amounts may be in (Localization module, managed in the back office): the enabled codes and the default.
/// </summary>
public interface ICurrencies
{
    /// <summary>Enabled currency codes and the default; null when the Localization module cannot be reached.</summary>
    Task<CurrencySettings?> GetAsync(CancellationToken cancellationToken);
}

public sealed record CurrencySettings(string Default, IReadOnlySet<string> Enabled);

/// <summary>One active item of a reference list.</summary>
public sealed record ReferenceListItem(string Code, IReadOnlyDictionary<string, string> Labels);

/// <summary>The caller's own access token, forwarded when a module calls another on the user's behalf.</summary>
public interface IUserCredentials
{
    string? AuthorizationHeader { get; }
}

public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    UserKind Kind { get; }

    /// <summary>Stable subject identifier from the identity provider.</summary>
    string UserId { get; }

    string? EmiratesId { get; }
    string? Email { get; }
    /// <summary>Display name per language as provided by the identity provider (e.g. fullnameen / fullnamear).</summary>
    LocalizedText Name { get; }

    /// <summary>Directory groups of a staff member (empty for citizens).</summary>
    IReadOnlyList<string> Groups { get; }
}

/// <summary>Roles (role codes) and effective permissions of the current back-office user.</summary>
public sealed record UserAccess(IReadOnlySet<string> Roles, IReadOnlySet<string> Permissions)
{
    public static readonly UserAccess None = new(new HashSet<string>(), new HashSet<string>());

    public bool Has(string permission) => Permissions.Contains(permission);
}

/// <summary>Resolves the current staff member's roles/permissions (from the Access service, cached).</summary>
public interface IAccessResolver
{
    Task<UserAccess> GetCurrentAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// The platform's current languages, owned by the Localization service (database) and cached in every service.
/// Inject <see cref="Dsp.Platform.Domain.Localization.LanguageSettings"/> directly for a per-resolution snapshot.
/// </summary>
public interface ILanguageCatalog
{
    LanguageSettings Current { get; }

    void Update(LanguageSettings settings);
}

/// <summary>
/// Cached staff permissions in this service instance. Cleared when the Access service announces a change
/// (roles, permissions or assignments), so revocations apply immediately instead of when the cache expires.
/// </summary>
public interface IAccessCache
{
    Task InvalidateAllAsync(CancellationToken cancellationToken = default);
}
