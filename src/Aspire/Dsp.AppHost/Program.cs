using Microsoft.Extensions.Hosting;
using Dsp.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// ---------------- Infrastructure ----------------
var sqlPassword = builder.AddParameter("sql-password", secret: true);
var sql = builder.AddSqlServer("sql", sqlPassword)
    .WithImageTag("2022-latest")
    .WithDataVolume("dsp-sql-data")
    .WithLifetime(ContainerLifetime.Persistent);

// One database per host process, one schema per module (each module owns its schema, migrations and outbox).
var deliveryDb = sql.AddDatabase("delivery-db", "dsp_delivery");
var platformDb = sql.AddDatabase("platform-db", "dsp_platform");
var workflowDb = sql.AddDatabase("workflow-db", "dsp_workflows");

var messaging = builder.AddRabbitMQ("messaging")
    .WithManagementPlugin()
    .WithDataVolume("dsp-rabbitmq-data")
    .WithLifetime(ContainerLifetime.Persistent);

// S3-compatible object storage (SeaweedFS, Apache-2.0). Production: any S3-compatible store.
var seaweed = builder.AddContainer("seaweedfs", "chrislusf/seaweedfs", builder.Configuration["Dsp:SeaweedFsTag"] ?? "latest")
    .WithArgs("server", "-s3", "-dir=/data", "-volume.max=0", "-master.volumeSizeLimitMB=256")
    .WithHttpEndpoint(targetPort: 8333, name: "s3")
    .WithVolume("dsp-seaweedfs-data", "/data")
    .WithLifetime(ContainerLifetime.Persistent);
var storage = builder.AddConnectionString("storage",
    ReferenceExpression.Create($"Endpoint={seaweed.GetEndpoint("s3")};AccessKey=dsp;SecretKey=dsp-local-dev"));

var smtp = builder.AddMailPit("smtp"); // web UI shows every email sent locally

// HTML → PDF for certificates (Gotenberg: Chromium, Apache-2.0). JavaScript off and network limited to its own temp
// files, so a certificate layout can never fetch or run anything.
var gotenberg = builder.AddContainer("gotenberg", "gotenberg/gotenberg", builder.Configuration["Dsp:GotenbergTag"] ?? "8")
    .WithArgs("gotenberg", "--chromium-disable-javascript=true", "--chromium-allow-list=^file:///tmp/.*", "--api-timeout=60s", "--log-level=warn")
    .WithHttpEndpoint(targetPort: 3000, name: "http")
    .WithLifetime(ContainerLifetime.Persistent);

// Virus scanning of uploads (ClamAV, GPL; used as a separate service). Opt-in locally: Dsp:ClamAv:Enabled=true. It
// downloads its signatures on first start (a few minutes) and needs about 1.5 GB of memory. Without it, Development
// accepts uploads unscanned (with a warning); every other environment refuses them.
IResourceBuilder<ContainerResource>? clamAv = null;
if (bool.TryParse(builder.Configuration["Dsp:ClamAv:Enabled"], out var clamAvEnabled) && clamAvEnabled)
{
    clamAv = builder.AddContainer("clamav", "clamav/clamav", builder.Configuration["Dsp:ClamAvTag"] ?? "stable")
        .WithBindMount("clamav/clamd.conf", "/etc/clamav/clamd.conf", isReadOnly: true)
        .WithEndpoint(targetPort: 3310, name: "clamd", scheme: "tcp")
        .WithVolume("dsp-clamav-db", "/var/lib/clamav") // signatures survive restarts
        .WithLifetime(ContainerLifetime.Persistent);
}

// ---------------- Hosts (modular monolith) ----------------
// Modules are the unit of design; hosts are the unit of deployment. Any module can move to its own host later
// (its Api project runs it alone) without code changes: only this composition and the gateway routes change.

// Platform: languages and UI text, back-office access (permissions), portal content, notifications.
var platform = builder.AddProject<Projects.Dsp_Platform_Host>("platform")
    .WithDspDefaults(builder).WithReference(messaging).WaitFor(messaging)
    .WithModuleDatabase(platformDb, "localization", "access", "content", "reference", "notifications")
    .WithReference(storage).WaitFor(seaweed)
    .WithReference(smtp);

// Delivery: the citizen journey (service catalogue, applications, documents, payments) and the registry of organisations and licences.
var delivery = builder.AddProject<Projects.Dsp_Delivery_Host>("delivery")
    .WithDspDefaults(builder).WithReference(messaging).WaitFor(messaging)
    .WithModuleDatabase(deliveryDb, "catalog", "applications", "documents", "payments", "registry")
    .WithReference(storage).WaitFor(seaweed)
    .WithEnvironment("Services__Gotenberg", gotenberg.GetEndpoint("http")).WaitFor(gotenberg)
    .WaitFor(platform);

// Workflow engine (Elsa): its own process for its background load, scaling and failure profile.
var workflow = builder.AddProject<Projects.Dsp_Workflow_Api>("workflow")
    .WithDspDefaults(builder).WithReference(workflowDb).WaitFor(workflowDb).WithReference(messaging).WaitFor(messaging)
    .WaitFor(platform);

if (clamAv is not null)
{
    // "ConnectionStrings__clamav=tcp://host:port": Documents (citizen uploads) and Content (media) scan through it.
    var clamd = ReferenceExpression.Create($"tcp://{clamAv.GetEndpoint("clamd").Property(EndpointProperty.HostAndPort)}");
    delivery.WithEnvironment("ConnectionStrings__clamav", clamd).WaitFor(clamAv);
    platform.WithEnvironment("ConnectionStrings__clamav", clamd).WaitFor(clamAv);
}

// Modules find each other by module name ("https+http://catalog"), wherever they are hosted.
var modules = new Dictionary<string, IResourceBuilder<ProjectResource>>
{
    ["localization"] = platform, ["access"] = platform, ["content"] = platform, ["reference"] = platform, ["notifications"] = platform,
    ["catalog"] = delivery, ["applications"] = delivery, ["documents"] = delivery, ["payments"] = delivery, ["registry"] = delivery,
    ["workflow"] = workflow,
};
foreach (var host in new[] { platform, delivery, workflow })
{
    host.WithModuleEndpoints(modules);
}

var gateway = builder.AddProject<Projects.Dsp_Gateway>("gateway")
    .WithDspDefaults(builder)
    .WithModuleEndpoints(modules)
    .WaitFor(platform).WaitFor(delivery).WaitFor(workflow)
    .WithExternalHttpEndpoints();

// ---------------- Frontends (npm workspace in src/Web) ----------------
// Fixed ports: the redirect URIs registered in IdentityServer / AD FS must match.
var authMode = builder.Environment.IsDevelopment() ? "dev" : "oidc"; // dev: persona sign-in with gateway dev tokens

builder.AddViteApp("portal", "../../Web/apps/portal")
    .WithReference(gateway).WaitFor(gateway)
    .WithEnvironment("VITE_AUTH_MODE", authMode)
    .WithEndpoint("http", e => e.Port = 5273)
    .WithExternalHttpEndpoints();

builder.AddViteApp("backoffice", "../../Web/apps/backoffice")
    .WithReference(gateway).WaitFor(gateway)
    .WithEnvironment("VITE_AUTH_MODE", authMode)
    .WithEndpoint("http", e => e.Port = 5274)
    .WithExternalHttpEndpoints();

builder.Build().Run();
