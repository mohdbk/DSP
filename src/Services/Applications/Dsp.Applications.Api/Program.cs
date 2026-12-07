using Dsp.Applications.Api;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;

// Runs the Applications module as its own service. Hosts (src/Hosts) run it together with other modules instead.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();
builder.AddApplicationsModule();
builder.AddDspMessagingBus();

var app = builder.Build();
await app.StartApplicationsModuleAsync();
app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
