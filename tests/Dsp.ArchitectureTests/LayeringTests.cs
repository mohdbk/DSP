using System.Reflection;
using NetArchTest.Rules;

namespace Dsp.ArchitectureTests;

/// <summary>
/// Enforces Clean Architecture in every microservice:
/// Domain → nothing; Application → Domain only; Infrastructure → Application/Domain; no service references another service.
/// </summary>
public sealed class LayeringTests
{
    public static readonly string[] Services = ["Catalog", "Applications", "Payments", "Documents", "Notifications", "Access", "Workflow", "Localization", "Content", "Registry", "Reference"];

    public static TheoryData<string> ServiceNames()
    {
        var data = new TheoryData<string>();
        foreach (var service in Services)
        {
            data.Add(service);
        }

        return data;
    }

    private static Assembly Load(string service, string layer) => Assembly.Load($"Dsp.{service}.{layer}");

    [Theory]
    [MemberData(nameof(ServiceNames))]
    public void Domain_depends_on_no_other_layer_or_framework(string service)
    {
        var result = Types.InAssembly(Load(service, "Domain")).ShouldNot().HaveDependencyOnAny(
            $"Dsp.{service}.Application", $"Dsp.{service}.Infrastructure", $"Dsp.{service}.Api",
            "Dsp.Platform.Application", "Dsp.Platform.Infrastructure", "Dsp.Platform.Web",
            "Microsoft.EntityFrameworkCore", "MassTransit", "Rebus", "Microsoft.AspNetCore", "Elsa").GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(ServiceNames))]
    public void Application_does_not_depend_on_infrastructure_or_frameworks(string service)
    {
        var result = Types.InAssembly(Load(service, "Application")).ShouldNot().HaveDependencyOnAny(
            $"Dsp.{service}.Infrastructure", $"Dsp.{service}.Api",
            "Dsp.Platform.Infrastructure", "Dsp.Platform.Web",
            "Microsoft.EntityFrameworkCore", "MassTransit", "Rebus", "Microsoft.AspNetCore", "Elsa", "NJsonSchema", "Amazon", "MailKit").GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(ServiceNames))]
    public void Services_never_reference_each_other(string service)
    {
        var others = Services.Where(s => s != service).Select(s => $"Dsp.{s}.").ToArray();
        foreach (var layer in new[] { "Domain", "Application", "Infrastructure" })
        {
            var result = Types.InAssembly(Load(service, layer)).ShouldNot().HaveDependencyOnAny(others).GetResult();
            Assert.True(result.IsSuccessful, $"{layer}: {Describe(result)}");
        }
    }

    private static string Describe(TestResult result) =>
        result.IsSuccessful ? string.Empty : "Violations: " + string.Join(", ", result.FailingTypeNames ?? []);
}
