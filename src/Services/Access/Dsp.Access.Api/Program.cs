using Dsp.Access.Api;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;

// Runs the Access module as its own service. Hosts (src/Hosts) run it together with other modules instead.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();
builder.AddAccessModule();
builder.AddDspMessagingBus();

var app = builder.Build();
await app.StartAccessModuleAsync();
app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
