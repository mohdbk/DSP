using Dsp.Access.Application.Roles;
using Dsp.Access.Infrastructure.Persistence;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Access.Infrastructure;

public static class DependencyInjection
{
    public const string DatabaseResource = "access-db";

    public static IHostApplicationBuilder AddAccessInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddDspSqlServer<AccessDbContext>(DatabaseResource);
        builder.AddDspMessaging<AccessDbContext>("access", typeof(DependencyInjection).Assembly); // keeps the platform's audit log
        builder.Services.AddScoped<IAccessRepository, AccessRepository>();
        builder.Services.AddScoped<Dsp.Access.Application.Staff.IStaffRepository, StaffRepository>();
        builder.Services.AddScoped<Dsp.Access.Application.Audit.IAuditStore, Audit.AuditStore>();
        builder.Services.AddScoped<Dsp.Access.Application.Audit.IAuditRetentionStore, Audit.AuditRetentionStore>();
        builder.Services.AddHostedService<Audit.AuditRetentionService>();
        return builder;
    }
}
