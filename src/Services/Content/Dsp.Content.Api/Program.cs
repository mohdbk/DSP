using Dsp.Content.Api;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;

// Runs the Content module as its own service. Hosts (src/Hosts) run it together with other modules instead.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();
builder.AddContentModule();
builder.AddDspMessagingBus();

var app = builder.Build();
await app.StartContentModuleAsync();
app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
