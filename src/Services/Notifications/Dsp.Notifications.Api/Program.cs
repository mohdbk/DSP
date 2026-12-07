using Dsp.Notifications.Api;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Web;

// Runs the Notifications module as its own service. Hosts (src/Hosts) run it together with other modules instead.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDspWebDefaults();
builder.AddNotificationsModule();
builder.AddDspMessagingBus();

var app = builder.Build();
await app.StartNotificationsModuleAsync();
app.UseDspWebDefaults();
app.MapDefaultEndpoints();
app.Run();
