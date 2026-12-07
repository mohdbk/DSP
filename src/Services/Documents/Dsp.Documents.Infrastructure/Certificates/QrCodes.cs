using Dsp.Documents.Application.Certificates;
using QRCoder;

namespace Dsp.Documents.Infrastructure.Certificates;

internal sealed class QrCodes : IQrCodes
{
    public string Svg(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var svg = new SvgQRCode(data).GetGraphic(4);
        var start = svg.IndexOf("<svg", StringComparison.Ordinal); // drop the XML declaration: the SVG is inlined in HTML
        return start > 0 ? svg[start..] : svg;
    }
}
