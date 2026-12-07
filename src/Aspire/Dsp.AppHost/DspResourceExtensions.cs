using Microsoft.Extensions.Configuration;

namespace Dsp.AppHost;

internal static class DspResourceExtensions
{
    /// <summary>
    /// Shared configuration for every DSP service: identity providers and (Development only) locally minted tokens.
    /// Values come from the AppHost's "Dsp:Auth" configuration (appsettings.json / user secrets).
    /// </summary>
    public static IResourceBuilder<ProjectResource> WithDspDefaults(this IResourceBuilder<ProjectResource> resource, IDistributedApplicationBuilder builder)
    {
        const string prefix = "Dsp:Auth:";
        foreach (var setting in builder.Configuration.GetSection("Dsp:Auth").AsEnumerable().Where(s => s.Value is not null))
        {
            var key = setting.Key[prefix.Length..].Replace(":", "__", StringComparison.Ordinal);
            resource.WithEnvironment($"Auth__{key}", setting.Value);
        }

        // Platform languages (multi-language; every enabled language is required in content unless "Required" narrows it).
        const string languagesPrefix = "Dsp:Localization:";
        foreach (var setting in builder.Configuration.GetSection("Dsp:Localization").AsEnumerable().Where(s => s.Value is not null))
        {
            resource.WithEnvironment($"Localization__{setting.Key[languagesPrefix.Length..].Replace(":", "__", StringComparison.Ordinal)}", setting.Value);
        }

        return resource;
    }

    /// <summary>Gives each module hosted here its connection string ("{module}-db"), all pointing at the host's database.</summary>
    public static IResourceBuilder<ProjectResource> WithModuleDatabase(this IResourceBuilder<ProjectResource> host,
        IResourceBuilder<SqlServerDatabaseResource> database, params string[] modules)
    {
        foreach (var module in modules)
        {
            host.WithReference(database, connectionName: $"{module}-db");
        }

        return host.WaitFor(database);
    }

    /// <summary>
    /// Service discovery by module name: "https+http://{module}" resolves to the host that runs the module, so code and
    /// gateway routes never change when a module moves between hosts.
    /// </summary>
    public static IResourceBuilder<T> WithModuleEndpoints<T>(this IResourceBuilder<T> resource, IReadOnlyDictionary<string, IResourceBuilder<ProjectResource>> modules)
        where T : IResourceWithEnvironment
    {
        foreach (var (module, host) in modules)
        {
            resource.WithEnvironment($"services__{module}__http__0", host.GetEndpoint("http"));
        }

        return resource;
    }
}
