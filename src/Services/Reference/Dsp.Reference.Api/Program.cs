using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;
using Dsp.Reference.Api;

// Runs the Reference module as its own service. The Platform host runs it together with other modules instead.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();
builder.AddReferenceModule();
builder.AddDspMessagingBus();

var app = builder.Build();
await app.StartReferenceModuleAsync();
app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
