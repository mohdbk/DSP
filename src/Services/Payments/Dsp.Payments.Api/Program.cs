using Dsp.Payments.Api;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;

// Runs the Payments module as its own service. Hosts (src/Hosts) run it together with other modules instead.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();
builder.AddPaymentsModule();
builder.AddDspMessagingBus();

var app = builder.Build();
await app.StartPaymentsModuleAsync();
app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
