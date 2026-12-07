using Dsp.Platform.Infrastructure.Http;
using Dsp.Platform.Infrastructure.Validation;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Workflow.Application.Abstractions;
using Dsp.Workflow.Infrastructure.Engine;
using Dsp.Workflow.Infrastructure.Engine.Processes;
using Dsp.Workflow.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Workflow.Infrastructure;

public static class DependencyInjection
{
    public const string DatabaseResource = "workflow-db";

    public static IHostApplicationBuilder AddWorkflowInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddDspSqlServer<WorkflowDbContext>(DatabaseResource);
        builder.AddDspMessaging<WorkflowDbContext>("workflow", typeof(DependencyInjection).Assembly);
        builder.AddDspElsa(DatabaseResource);

        builder.Services.AddScoped<IHumanTaskRepository, HumanTaskRepository>();
        builder.Services.AddScoped<IProcessRepository, ProcessRepository>();
        builder.Services.AddScoped<IApplicationDataStore, ApplicationDataStore>();
        builder.Services.AddScoped<IWorkingCalendarRepository, WorkingCalendarRepository>();
        builder.Services.AddScoped<IWorkflowTimerRepository, WorkflowTimerRepository>();
        builder.Services.AddScoped<IQueueSettingsRepository, QueueSettingsRepository>();
        builder.Services.AddScoped<IRestConnectorRepository, RestConnectorRepository>();
        builder.Services.AddScoped<IStepResultStore, StepResultStore>();
        builder.AddReferenceLists(); // reasons officers pick for a decision
        builder.AddCurrencies(); // payment requests fall back to the default currency
        builder.Services.AddHttpClient(Connectors.HttpRestCaller.ClientName);
        builder.Services.AddScoped<IRestCaller, Connectors.HttpRestCaller>();
        builder.Services.AddHostedService<WorkflowClockService>();
        builder.Services.AddHostedService<ProcessSeeder>();
        builder.Services.AddScoped<IWorkflowEngine, ElsaWorkflowEngine>();
        builder.Services.AddScoped<IProcessDeployer, ElsaProcessDeployer>();
        return builder;
    }
}
