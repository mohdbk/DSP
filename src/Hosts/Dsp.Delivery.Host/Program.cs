using Dsp.Applications.Api;
using Dsp.Catalog.Api;
using Dsp.Documents.Api;
using Dsp.Payments.Api;
using Dsp.Platform.Application;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;
using Dsp.Registry.Api;

// Delivery host (modular monolith): Citizen journey: service catalogue, applications, documents, payments and the registry of organisations and licences.
// Each module keeps its own code, database schema, migrations and outbox; the host only composes them, so any module can
// later run as its own service (its Api project) without code changes.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();

builder.AddCatalogModule();
builder.AddApplicationsModule();
builder.AddDocumentsModule();
builder.AddPaymentsModule();
builder.AddRegistryModule();

builder.AddDspMessagingBus();                // one bus for all modules; each keeps its own queues
builder.Services.ForbidUnkeyedModulePorts(); // a module must never pick up another module's database by accident

var app = builder.Build();
await app.StartCatalogModuleAsync();
await app.StartApplicationsModuleAsync();
await app.StartDocumentsModuleAsync();
await app.StartPaymentsModuleAsync();
await app.StartRegistryModuleAsync();

app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
