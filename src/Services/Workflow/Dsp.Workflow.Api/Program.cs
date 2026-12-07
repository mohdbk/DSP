using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Platform.Web;
using Dsp.Workflow.Api;
using Dsp.Workflow.Application;
using Dsp.Workflow.Infrastructure;
using Dsp.Workflow.Infrastructure.Engine;
using Dsp.Workflow.Infrastructure.Persistence;
using Elsa.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddDspWebDefaults(typeof(Program).Assembly);
builder.Services.AddWorkflowApplication();
builder.AddWorkflowInfrastructure();
builder.AddDspMessagingBus();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.MigrateDatabaseAsync<WorkflowDbContext>(); // Elsa migrates its own schema (RunMigrations = true)
}

app.UseDspWebDefaults();
app.UseMiddleware<ElsaApiGuard>();          // DSP permissions in front of Elsa's API
app.UseWorkflowsApi(ElsaSetup.ApiRoutePrefix);
app.MapDefaultEndpoints();
app.Run();
