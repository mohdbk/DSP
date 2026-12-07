using System.Reflection;
using Dsp.Platform.Application;
using Dsp.Platform.Infrastructure.Persistence;

namespace Dsp.ArchitectureTests;

/// <summary>
/// Modules sharing a host each receive their own unit of work and event bus, matched by module key. The key comes from the
/// assembly name ("Dsp.Catalog.Application" → "catalog") and the database registration from the connection name
/// ("catalog-db" → "catalog"): they must agree, or a module would silently write to another module's database.
/// </summary>
public sealed class ModuleConventionTests
{
    [Theory]
    [MemberData(nameof(LayeringTests.ServiceNames), MemberType = typeof(LayeringTests))]
    public void Module_key_matches_its_database_registration(string service)
    {
        var infrastructure = Assembly.Load($"Dsp.{service}.Infrastructure");
        var resource = infrastructure.GetTypes()
            .Where(t => t.Name == "DependencyInjection")
            .Select(t => t.GetField("DatabaseResource", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() as string)
            .Single(v => v is not null)!;

        var key = ModuleServices.KeyFor(Assembly.Load($"Dsp.{service}.Application"));

        Assert.Equal(key, DatabaseExtensions.SchemaFor(resource));
        Assert.Equal(key, ModuleServices.KeyFor(infrastructure));
    }
}
