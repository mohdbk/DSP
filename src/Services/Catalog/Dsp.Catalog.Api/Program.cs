using Dsp.Catalog.Api;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;

// Runs the Catalog module as its own service. Hosts (src/Hosts) run it together with other modules instead.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();
builder.AddCatalogModule();
builder.AddDspMessagingBus();

var app = builder.Build();
await app.StartCatalogModuleAsync();
app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
