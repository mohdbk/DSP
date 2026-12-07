using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;
using Dsp.Registry.Api;

// Runs the Registry module as its own service. The Delivery host runs it together with other modules instead.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();
builder.AddRegistryModule();
builder.AddDspMessagingBus();

var app = builder.Build();
await app.StartRegistryModuleAsync();
app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
