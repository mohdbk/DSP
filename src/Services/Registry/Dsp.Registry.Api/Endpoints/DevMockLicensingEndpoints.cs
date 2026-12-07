using Dsp.Platform.Web.Endpoints;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace Dsp.Registry.Api.Endpoints;

/// <summary>
/// Development only: a stand-in for the licensing system, so the seeded "licensing (development)" lookup connector can be
/// exercised without the real one. Trade licence numbers starting with "CN-" exist (except "CN-404..."); others do not.
/// </summary>
internal sealed class DevMockLicensingEndpoints(IWebHostEnvironment environment) : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        if (!environment.IsDevelopment())
        {
            return;
        }

        app.MapGet("/api/registry/dev/mock-licensing/{authority}/{number}", (string authority, string number) =>
                !number.StartsWith("CN-", StringComparison.OrdinalIgnoreCase) || number.StartsWith("CN-404", StringComparison.OrdinalIgnoreCase)
                    ? Results.NotFound()
                    : Results.Ok(new
                    {
                        licence = new { number = number.ToUpperInvariant(), authority = authority.ToUpperInvariant(), issueDate = "2021-03-14" },
                        nameEn = $"Licensed Trading {number.ToUpperInvariant()} LLC",
                        nameAr = $"التجارة المرخصة {number.ToUpperInvariant()} ذ.م.م",
                        legalForm = "llc",
                        sector = "private",
                        established = true,
                        activities = new[] { "4610", "4690" },
                    }))
            .ExcludeFromDescription()
            .AllowAnonymous()
            .WithTags("Development");
    }
}
