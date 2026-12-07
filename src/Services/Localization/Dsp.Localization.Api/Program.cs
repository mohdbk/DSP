using Dsp.Localization.Api;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;

// Runs the Localization module as its own service. Hosts (src/Hosts) run it together with other modules instead.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();
builder.AddLocalizationModule();
builder.AddDspMessagingBus();

var app = builder.Build();
await app.StartLocalizationModuleAsync();
app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
