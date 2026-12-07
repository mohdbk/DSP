using System.Text.Json.Nodes;
using Dsp.Documents.Domain.Certificates;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Documents.Domain.Tests;

public class CertificateTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    private static LocalizedText L(string en) => LocalizedText.Of(("en", en), ("ar", en));

    private static CertificateTemplate Template(string html = "<p>{{certificate.number}}</p>") =>
        CertificateTemplate.Create("licence-certificate", L("Licence"), html, PageOrientation.Portrait, "admin", Now).Value;

    [Fact]
    public void Placeholders_are_filled_and_escaped()
    {
        var data = JsonNode.Parse("""
            {"application":{"applicantName":{"en":"Sara <b>&</b>","ar":"سارة"}},"item":{"expiresAt":"2027-12-04T10:00:00+00:00","activities":["4610","4690"]},
             "data":{"years":3}}
            """)!.AsObject();
        var html = TemplateRenderer.Render(
            "<p>{{application.applicantName.en}} / {{application.applicantName.ar}}</p><p>{{item.expiresAt|date}} {{item.activities}} {{data.years}} [{{data.missing}}]</p>{{qr}}<a>{{verifyUrl}}</a>",
            data, "<svg id='qr'></svg>", "https://x.test/verify/ABC?a=1&b=2");
        Assert.Equal("<p>Sara &lt;b&gt;&amp;&lt;/b&gt; / سارة</p><p>2027-12-04 4610, 4690 3 []</p><svg id='qr'></svg><a>https://x.test/verify/ABC?a=1&amp;b=2</a>",
            html.Replace("&#1587;&#1575;&#1585;&#1577;", "سارة"));
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<img src=\"https://evil.test/x.png\">")]
    [InlineData("<img src=x onerror=alert(1)>")]
    [InlineData("<div style=\"background:url('http://evil.test')\"></div>")]
    [InlineData("<iframe src=\"data:text/html,x\"></iframe>")]
    [InlineData("<a href=\"javascript:alert(1)\">x</a>")]
    [InlineData("<link rel=stylesheet href=//evil.test/a.css>")]
    [InlineData("<style>@import 'x.css';</style>")]
    [InlineData("<p>{{applicant.name}}</p>")] // unknown root (typo)
    [InlineData("<meta http-equiv=\"refresh\" content=\"0\">")]
    [InlineData("<meta name=\"x\" content=\"y\">")]
    public void Unsafe_or_mistyped_layouts_are_refused(string html) =>
        Assert.True(CertificateTemplate.Create("x", L("X"), html, PageOrientation.Portrait, "admin", Now).IsFailure);

    [Fact]
    public void Inline_images_and_styles_are_allowed_and_versions_increase()
    {
        Assert.True(CertificateTemplate.Create("x", L("X"), "<meta charset=\"utf-8\"><p>{{certificate.number}}</p>", PageOrientation.Portrait, "admin", Now).IsSuccess);
        var template = Template("<style>h1{color:#b68a35}</style><img src=\"data:image/png;base64,AAAA\"><h1>{{certificate.title.en}}</h1>");
        Assert.Equal(1, template.Version);
        Assert.True(template.Update(L("Licence"), "<p>{{item.number}}</p>", PageOrientation.Landscape, "admin", Now).IsSuccess);
        Assert.Equal((2, PageOrientation.Landscape), (template.Version, template.Orientation));
    }

    [Fact]
    public void Status_follows_the_record_and_final_states_stay()
    {
        var certificate = Certificate.Issue(Guid.NewGuid(), Guid.NewGuid(), "CRT-2026-000001", Certificate.NewVerificationCode(), Template(), L("Sara"),
            Guid.NewGuid(), Guid.NewGuid(), "citizen-1", null, "{}", "<p/>", "k", Now.AddYears(1), Now);
        Assert.Equal(12, certificate.VerificationCode.Length);
        Assert.DoesNotContain(certificate.VerificationCode, ch => ch is '0' or 'O' or '1' or 'I');
        Assert.Equal(CertificateStatus.Valid, certificate.EffectiveStatus(Now));
        Assert.Equal(CertificateStatus.Expired, certificate.EffectiveStatus(Now.AddYears(2)));

        Assert.True(certificate.SetStatus(CertificateStatus.Suspended, "Record suspended", Now).IsSuccess);
        Assert.True(certificate.SetStatus(CertificateStatus.Valid, "Record resumed", Now).IsSuccess);
        Assert.True(certificate.SetStatus(CertificateStatus.Revoked, "Issued in error", Now).IsSuccess);
        Assert.True(certificate.SetStatus(CertificateStatus.Valid, null, Now).IsFailure);
        Assert.Equal(("Issued in error", CertificateStatus.Revoked), (certificate.StatusReason, certificate.EffectiveStatus(Now)));
    }

    [Fact]
    public void The_sample_layout_is_valid() =>
        Assert.True(CertificateTemplate.Create("sample-certificate", L("Certificate"), SampleLayout.Html, PageOrientation.Portrait, "seed", Now).IsSuccess);
}
