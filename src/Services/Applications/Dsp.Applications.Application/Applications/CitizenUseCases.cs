using Dsp.Platform.Application.Lists;
using Dsp.Applications.Application.Backoffice;
using System.Text.Json;
using Dsp.Applications.Application.Abstractions;
using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Application.Abstractions;
using Dsp.Platform.Application.Messaging;
using Dsp.Platform.Domain;

namespace Dsp.Applications.Application.Applications;

/// <param name="OrganizationId">Apply on behalf of this organisation (the citizen must be allowed to act for it for this service).</param>
/// <param name="RegistryItemId">The registry item the application is about (held by the citizen, or by the organisation).</param>
public sealed record SubmitApplicationCommand(Guid ServiceId, JsonElement Data, Guid? OrganizationId = null, Guid? RegistryItemId = null)
    : ICommand<SubmitApplicationResult>;

internal sealed class SubmitApplicationHandler(
    ICatalogClient catalog, IRegistryClient registry, IFormDataValidator validator, IReferenceNumberGenerator referenceNumbers,
    IApplicationRepository repository, IApplicationDraftRepository drafts, ICurrentUser user, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<SubmitApplicationCommand, SubmitApplicationResult>
{
    public async Task<Result<SubmitApplicationResult>> Handle(SubmitApplicationCommand command, CancellationToken cancellationToken)
    {
        var service = await catalog.GetPublishedServiceAsync(command.ServiceId, cancellationToken);
        if (service is null)
        {
            return Error.NotFound("Applications.ServiceNotFound", $"Service '{command.ServiceId}' was not found or has no internal application form.");
        }

        var data = await validator.ValidateAsync(service.FormSchemaJson, command.Data, cancellationToken);
        if (data.IsFailure)
        {
            return data.Error;
        }

        if (SubmissionRules.Check(service, data.Value) is { } notMet)
        {
            return notMet;
        }

        if (service.RegistersEntities && await registry.CheckEntityRegistrationAsync(service.Code, data.Value, cancellationToken) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        ApplicantContext context = new(null, null);
        if (command.OrganizationId is not null || command.RegistryItemId is not null)
        {
            var resolved = await registry.ResolveAsync(command.OrganizationId, service.Code, command.RegistryItemId, cancellationToken);
            if (resolved.IsFailure)
            {
                return resolved.Error;
            }

            context = resolved.Value;
        }

        var applicant = new Applicant(user.UserId, user.Name, user.EmiratesId, user.Email);
        var reference = await referenceNumbers.NextAsync(cancellationToken);
        var application = ServiceApplication.Submit(reference, service, applicant, data.Value, clock.GetUtcNow(), context.OnBehalfOf, context.SubjectItem);
        if (application.IsFailure)
        {
            return application.Error;
        }

        repository.Add(application.Value);
        if (await drafts.GetAsync(user.UserId, command.ServiceId, cancellationToken) is { } draft)
        {
            drafts.Remove(draft); // submitted: the draft has served its purpose
        }

        await unitOfWork.SaveChangesAsync(cancellationToken); // stages ApplicationSubmitted in the outbox → starts the workflow
        return new SubmitApplicationResult(application.Value.Id, reference, application.Value.Status);
    }
}

public sealed record ResubmitApplicationCommand(Guid Id, JsonElement Data) : ICommand<Unit>;

internal sealed class ResubmitApplicationHandler(IApplicationRepository repository, IFormDataValidator validator, IRegistryClient registry, CitizenAccess access, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<ResubmitApplicationCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ResubmitApplicationCommand command, CancellationToken cancellationToken)
    {
        var application = await repository.GetAsync(command.Id, cancellationToken);
        if (await access.CheckManageAsync(application, command.Id, cancellationToken) is { } denied)
        {
            return denied;
        }

        // Returned for correction of some parts only: keep everything else as it was, take just those parts from the citizen.
        var submitted = application!.CorrectionFields.Count > 0 ? MergeCorrection(application.Data, command.Data, application.CorrectionFields) : command.Data;
        var data = await validator.ValidateAsync(application.Service.FormSchemaJson, submitted, cancellationToken);
        if (data.IsFailure)
        {
            return data.Error;
        }

        if (SubmissionRules.Check(application!.Service, data.Value) is { } notMet)
        {
            return notMet;
        }

        if (application.Service.RegistersEntities
            && await registry.CheckEntityRegistrationAsync(application.Service.Code, data.Value, cancellationToken) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var result = application.Resubmit(data.Value, clock.GetUtcNow());
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }

    /// <summary>The stored data with only the <paramref name="fields"/> taken from the submitted data (removed when absent there).</summary>
    private static JsonElement MergeCorrection(string storedJson, JsonElement submitted, IReadOnlyList<string> fields)
    {
        var merged = System.Text.Json.Nodes.JsonNode.Parse(storedJson) as System.Text.Json.Nodes.JsonObject ?? [];
        var incoming = submitted.ValueKind == JsonValueKind.Object ? System.Text.Json.Nodes.JsonObject.Create(submitted) : null;
        foreach (var field in fields)
        {
            if (incoming is not null && incoming.TryGetPropertyValue(field, out var value))
            {
                merged[field] = value?.DeepClone();
            }
            else
            {
                merged.Remove(field);
            }
        }

        return JsonSerializer.SerializeToElement(merged);
    }
}

public sealed record CancelApplicationCommand(Guid Id) : ICommand<Unit>;

internal sealed class CancelApplicationHandler(IApplicationRepository repository, CitizenAccess access, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<CancelApplicationCommand, Unit>
{
    public async Task<Result<Unit>> Handle(CancelApplicationCommand command, CancellationToken cancellationToken)
    {
        var application = await repository.GetAsync(command.Id, cancellationToken);
        if (await access.CheckManageAsync(application, command.Id, cancellationToken) is { } denied)
        {
            return denied;
        }

        var result = application!.Cancel(clock.GetUtcNow());
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record GetMyApplicationsQuery(ListRequest List) : IQuery<ListPage<ApplicationSummaryDto>>;

/// <summary>The citizen's own applications plus those made for organisations they currently represent.</summary>
internal sealed class GetMyApplicationsHandler(IApplicationRepository repository, ICurrentUser user, IOrganizationAccess organizations, IListExecutor lists)
    : IQueryHandler<GetMyApplicationsQuery, ListPage<ApplicationSummaryDto>>
{
    public async Task<Result<ListPage<ApplicationSummaryDto>>> Handle(GetMyApplicationsQuery query, CancellationToken cancellationToken)
    {
        var represented = await organizations.RepresentedAsync(cancellationToken);
        var page = await lists.ExecuteAsync(repository.QueryForCitizen(user.UserId, [.. represented]), ApplicationLists.Spec(repository), query.List,
            repository.ListColumns, cancellationToken);
        return page.IsFailure ? page.Error : page.Value.Map(a => a.ToSummary());
    }
}

public sealed record GetMyApplicationQuery(Guid Id) : IQuery<ApplicationDetailDto>;

internal sealed class GetMyApplicationHandler(IApplicationRepository repository, CitizenAccess access) : IQueryHandler<GetMyApplicationQuery, ApplicationDetailDto>
{
    public async Task<Result<ApplicationDetailDto>> Handle(GetMyApplicationQuery query, CancellationToken cancellationToken)
    {
        var application = await repository.GetAsync(query.Id, cancellationToken);

        // Another citizen's application is reported as "not found" so IDs can't be probed.
        if (application is null || !await access.CanViewAsync(application, cancellationToken))
        {
            return ApplicationErrors.NotFound(query.Id);
        }

        return application.ToDetail(forStaff: false) with
        {
            CanManage = await access.CanManageAsync(application, cancellationToken),
            SubmittedBy = application.OnBehalfOf is null ? null : application.Applicant.Name,
        };
    }
}

/// <summary>
/// Who may see and act on an application. A citizen's own application: only them. An application made for an
/// organisation: its current representatives may see it, and those authorised for the service may correct or cancel it
/// (whoever submitted it loses access once they no longer represent the organisation).
/// </summary>
internal sealed class CitizenAccess(ICurrentUser user, IOrganizationAccess organizations)
{
    public async Task<bool> CanViewAsync(ServiceApplication application, CancellationToken cancellationToken) =>
        application.OnBehalfOf is { } org
            ? (await organizations.RepresentedAsync(cancellationToken)).Contains(org.OrganizationId)
            : application.IsOwnedBy(user.UserId);

    public async Task<bool> CanManageAsync(ServiceApplication application, CancellationToken cancellationToken) =>
        application.OnBehalfOf is { } org
            ? await organizations.CanActAsync(org.OrganizationId, application.Service.Code, cancellationToken)
            : application.IsOwnedBy(user.UserId);

    /// <summary>NotFound when the citizen cannot see it; Forbidden when they can see but not act on it.</summary>
    public async Task<Error?> CheckManageAsync(ServiceApplication? application, Guid id, CancellationToken cancellationToken)
    {
        if (application is null || !await CanViewAsync(application, cancellationToken))
        {
            return ApplicationErrors.NotFound(id);
        }

        return await CanManageAsync(application, cancellationToken)
            ? null
            : Error.Forbidden("Applications.NotAuthorised", "You are not authorised to act on this application for the organisation.");
    }
}
