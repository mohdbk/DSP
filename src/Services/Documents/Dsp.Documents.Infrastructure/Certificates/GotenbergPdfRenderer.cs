using System.Net.Http.Headers;
using System.Text;
using Dsp.Documents.Application.Certificates;
using Dsp.Documents.Domain.Certificates;

namespace Dsp.Documents.Infrastructure.Certificates;

/// <summary>
/// Renders HTML to PDF with Gotenberg (Chromium; Apache-2.0), run as a container next to the hosts. The container is
/// started with JavaScript disabled and network access limited to its own files, so a layout cannot fetch anything.
/// </summary>
internal sealed class GotenbergPdfRenderer(HttpClient http) : IPdfRenderer
{
    public async Task<byte[]> RenderAsync(string html, PageOrientation orientation, CancellationToken cancellationToken)
    {
        using var form = new MultipartFormDataContent();
        var page = new ByteArrayContent(Encoding.UTF8.GetBytes(html));
        page.Headers.ContentType = new MediaTypeHeaderValue("text/html") { CharSet = "utf-8" };
        form.Add(page, "files", "index.html");
        foreach (var (name, value) in new[]
        {
            ("paperWidth", "8.27"), ("paperHeight", "11.7"), // A4 in inches
            ("marginTop", "0"), ("marginBottom", "0"), ("marginLeft", "0"), ("marginRight", "0"),
            ("printBackground", "true"),
            ("landscape", orientation == PageOrientation.Landscape ? "true" : "false"),
        })
        {
            form.Add(new StringContent(value), name);
        }

        using var response = await http.PostAsync("forms/chromium/convert/html", form, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException($"PDF rendering failed ({(int)response.StatusCode}): {detail[..Math.Min(detail.Length, 300)]}");
        }

        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }
}
