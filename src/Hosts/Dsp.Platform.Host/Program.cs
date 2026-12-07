using Dsp.Access.Api;
using Dsp.Content.Api;
using Dsp.Localization.Api;
using Dsp.Notifications.Api;
using Dsp.Platform.Application;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;
using Dsp.Reference.Api;

// Platform host (modular monolith): Platform capabilities every portal and module relies on: languages and UI text, back-office access, portal content, reference lists, notifications.
// Each module keeps its own code, database schema, migrations and outbox; the host only composes them, so any module can
// later run as its own service (its Api project) without code changes.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();

builder.AddLocalizationModule();
builder.AddAccessModule();
builder.AddContentModule();
builder.AddReferenceModule();
builder.AddNotificationsModule();

builder.AddDspMessagingBus();                // one bus for all modules; each keeps its own queues
builder.Services.ForbidUnkeyedModulePorts(); // a module must never pick up another module's database by accident

var app = builder.Build();
await app.StartLocalizationModuleAsync();
await app.StartAccessModuleAsync();
await app.StartContentModuleAsync();
await app.StartReferenceModuleAsync();
await app.StartNotificationsModuleAsync();

app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
