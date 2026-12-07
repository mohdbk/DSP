using Dsp.Documents.Api;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;

// Runs the Documents module as its own service. Hosts (src/Hosts) run it together with other modules instead.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();
builder.AddDocumentsModule();
builder.AddDspMessagingBus();

var app = builder.Build();
await app.StartDocumentsModuleAsync();
app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
