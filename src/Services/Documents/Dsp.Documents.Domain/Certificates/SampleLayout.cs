namespace Dsp.Documents.Domain.Certificates;

/// <summary>A bilingual starting layout (seeded in Development; a test keeps it valid).</summary>
public static class SampleLayout
{
    public const string Html = """
        <!doctype html>
        <html><head><meta charset="utf-8"><style>
          body { margin: 0; font-family: 'Noto Sans', 'Noto Naskh Arabic', Arial, sans-serif; color: #232528; }
          .page { box-sizing: border-box; width: 210mm; height: 297mm; padding: 18mm; border: 6mm solid #b68a35; }
          .head { display: flex; justify-content: space-between; align-items: baseline; border-bottom: 1px solid #b68a35; padding-bottom: 6mm; }
          .head h1 { font-size: 22pt; margin: 0; } .head h1[lang=ar] { direction: rtl; }
          table { width: 100%; margin-top: 12mm; border-collapse: collapse; font-size: 12pt; }
          td { padding: 3mm 0; border-bottom: 1px solid #e5e5e5; vertical-align: top; }
          td.ar { text-align: right; direction: rtl; }
          .foot { display: flex; justify-content: space-between; align-items: flex-end; margin-top: 18mm; font-size: 10pt; }
          .qr svg { width: 32mm; height: 32mm; }
        </style></head>
        <body><div class="page">
          <div class="head"><h1>{{certificate.title.en}}</h1><h1 lang="ar">{{certificate.title.ar}}</h1></div>
          <table>
            <tr><td>Certificate number</td><td>{{certificate.number}}</td><td class="ar">رقم الشهادة</td></tr>
            <tr><td>Issued to</td><td>{{certificate.holderName.en}}<br>{{certificate.holderName.ar}}</td><td class="ar">صدرت إلى</td></tr>
            <tr><td>Service</td><td>{{application.serviceName.en}}<br>{{application.serviceName.ar}}</td><td class="ar">الخدمة</td></tr>
            <tr><td>Application</td><td>{{application.referenceNumber}}</td><td class="ar">رقم الطلب</td></tr>
            <tr><td>Record</td><td>{{item.number}}</td><td class="ar">رقم السجل</td></tr>
            <tr><td>Valid until</td><td>{{item.expiresAt|date}}</td><td class="ar">صالحة حتى</td></tr>
            <tr><td>Issued on</td><td>{{certificate.issuedAt|date}}</td><td class="ar">تاريخ الإصدار</td></tr>
          </table>
          <div class="foot"><div>Verify at / للتحقق: {{verifyUrl}}<br>Code / الرمز: {{certificate.verificationCode}}</div><div class="qr">{{qr}}</div></div>
        </div></body></html>
        """;
}
