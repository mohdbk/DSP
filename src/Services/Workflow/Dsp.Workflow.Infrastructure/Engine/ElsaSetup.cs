using Dsp.Workflow.Infrastructure.Engine.Activities;
using Dsp.Workflow.Infrastructure.Engine.Workflows;
using Elsa;
using Elsa.Extensions;
using Elsa.Persistence.EFCore.Extensions;
using Elsa.Persistence.EFCore.Modules.Management;
using Elsa.Persistence.EFCore.Modules.Runtime;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Workflow.Infrastructure.Engine;

public static class ElsaSetup
{
    /// <summary>Route prefix of Elsa's REST API (consumed by the future DSP Service Studio).</summary>
    public const string ApiRoutePrefix = "api/workflow/elsa";

    /// <summary>
    /// Elsa 3 server: management (definitions) + runtime (instances, bookmarks) persisted in the Workflow service's
    /// own SQL Server database (schema "Elsa", migrated by Elsa). Elsa's identity module is not used: the API is
    /// protected by DSP authentication + permissions (see the Api project's ElsaApiGuard).
    /// </summary>
    public static IHostApplicationBuilder AddDspElsa(this IHostApplicationBuilder builder, string connectionName)
    {
        var connectionString = builder.Configuration.GetConnectionString(connectionName)
            ?? throw new InvalidOperationException($"Connection string '{connectionName}' is not configured.");

        EndpointSecurityOptions.DisableSecurity();

        builder.Services.AddElsa(elsa =>
        {
            elsa.UseWorkflowManagement(management => management.UseEntityFrameworkCore(ef =>
            {
                ef.UseSqlServer(connectionString);
                ef.RunMigrations = true;
            }));

            elsa.UseWorkflowRuntime(runtime => runtime.UseEntityFrameworkCore(ef =>
            {
                ef.UseSqlServer(connectionString);
                ef.RunMigrations = true;
            }));

            elsa.UseWorkflowsApi();
            elsa.UseJavaScript();

            elsa.AddActivitiesFrom<HumanTask>();
            elsa.AddWorkflow<DefaultApprovalWorkflow>();
        });

        builder.Services.AddNotificationHandler<CancelledTaskCleanup>();

        return builder;
    }
}
