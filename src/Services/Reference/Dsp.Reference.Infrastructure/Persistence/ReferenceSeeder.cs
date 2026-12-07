using Dsp.Platform.Domain.Localization;
using Dsp.Reference.Domain.Lists;
using Microsoft.EntityFrameworkCore;

namespace Dsp.Reference.Infrastructure.Persistence;

/// <summary>Seeds starter lists (adds missing lists only; never changes lists administrators edited).</summary>
public static class ReferenceSeeder
{
    private static LocalizedText L(string en, string ar) => LocalizedText.Of(("en", en), ("ar", ar));

    private static readonly (string Code, LocalizedText Name, (string Code, LocalizedText Label)[] Items)[] Lists =
    [
        ("legal-forms", L("Legal forms", "الأشكال القانونية"),
        [
            ("llc", L("Limited liability company", "شركة ذات مسؤولية محدودة")),
            ("sole-establishment", L("Sole establishment", "مؤسسة فردية")),
            ("public-joint-stock", L("Public joint stock company", "شركة مساهمة عامة")),
            ("private-joint-stock", L("Private joint stock company", "شركة مساهمة خاصة")),
            ("partnership", L("Partnership", "شركة تضامن")),
            ("foreign-branch", L("Branch of a foreign company", "فرع شركة أجنبية")),
            ("civil-company", L("Civil company", "شركة مدنية")),
        ]),
        ("sectors", L("Sectors", "القطاعات"),
        [
            ("private", L("Private", "خاص")),
            ("government", L("Government", "حكومي")),
            ("semi-government", L("Semi-government", "شبه حكومي")),
        ]),
        ("emirates", L("Emirates", "الإمارات"),
        [
            ("abu-dhabi", L("Abu Dhabi", "أبوظبي")),
            ("dubai", L("Dubai", "دبي")),
            ("sharjah", L("Sharjah", "الشارقة")),
            ("ajman", L("Ajman", "عجمان")),
            ("umm-al-quwain", L("Umm Al Quwain", "أم القيوين")),
            ("ras-al-khaimah", L("Ras Al Khaimah", "رأس الخيمة")),
            ("fujairah", L("Fujairah", "الفجيرة")),
        ]),
        // Reasons officers pick for a decision (task outcomes name the list); generic starters the ministry edits.
        ("rejection-reasons", L("Rejection reasons", "أسباب الرفض"),
        [
            ("conditions-not-met", L("The service conditions are not met", "شروط الخدمة غير مستوفاة")),
            ("documents-invalid", L("The documents are not valid", "المستندات غير صالحة")),
            ("documents-expired", L("A document has expired", "انتهت صلاحية أحد المستندات")),
            ("data-mismatch", L("The details do not match official records", "البيانات لا تطابق السجلات الرسمية")),
            ("duplicate-request", L("A request for the same purpose already exists", "يوجد طلب سابق للغرض نفسه")),
            ("not-eligible", L("The applicant is not eligible for this service", "مقدم الطلب غير مؤهل لهذه الخدمة")),
        ]),
        ("correction-reasons", L("Correction reasons", "أسباب إعادة الطلب للتعديل"),
        [
            ("missing-information", L("Some information is missing", "بعض البيانات ناقصة")),
            ("incorrect-information", L("Some information is incorrect", "بعض البيانات غير صحيحة")),
            ("unclear-document", L("A document is unclear or unreadable", "أحد المستندات غير واضح أو غير مقروء")),
            ("missing-document", L("A required document is missing", "أحد المستندات المطلوبة غير مرفق")),
            ("name-mismatch", L("The names do not match the documents", "الأسماء لا تطابق المستندات")),
        ]),
    ];

    public static async Task SeedAsync(ReferenceDbContext db, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var existing = (await db.Lists.Select(l => l.Id).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var (code, name, items) in Lists.Where(l => !existing.Contains(l.Code)))
        {
            var list = ReferenceList.Create(code, name, null, null, "seed", now).Value;
            var order = 0;
            foreach (var (itemCode, label) in items)
            {
                list.UpsertItem(itemCode, label, order += 10, null, null, "seed", now);
            }

            db.Lists.Add(list);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
