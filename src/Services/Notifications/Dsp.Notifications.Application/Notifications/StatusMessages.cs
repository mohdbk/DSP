using Dsp.Notifications.Domain.Notifications;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Notifications.Application.Notifications;

/// <summary>
/// Notification templates are managed in the database by the Localization service (namespace "notifications",
/// keys "status.{Status}.title|body|noteSuffix"). Returns the language's templates (only the keys it has).
/// </summary>
public interface INotificationTemplateSource
{
    Task<IReadOnlyDictionary<string, string>> GetAsync(string language, CancellationToken cancellationToken);
}

/// <summary>
/// Builds lifecycle notifications in every enabled language from the database templates, falling back to the
/// built-in en/ar texts below when a template is missing or the Localization service is unreachable.
/// Placeholders: {reference}, {service}, {note}.
/// </summary>
public static class StatusMessages
{
    private sealed record Template(string Title, string Body, string NoteSuffix);

    private static readonly Dictionary<string, Dictionary<string, Template>> Templates = new()
    {
        ["en"] = new()
        {
            ["Submitted"] = new("Application received", "Your application {reference} for {service} has been received.", ""),
            ["PendingPayment"] = new("Payment required", "Payment required — {service} ({reference}).", " Note: {note}"),
            ["UnderReview"] = new("Application under review", "Application under review — {service} ({reference}).", " Note: {note}"),
            ["ReturnedForCorrection"] = new("Action required: correct your application", "Action required: correct your application — {service} ({reference}).", " Note: {note}"),
            ["Approved"] = new("Application approved", "Application approved — {service} ({reference}).", " Note: {note}"),
            ["Rejected"] = new("Application rejected", "Application rejected — {service} ({reference}).", " Note: {note}"),
            ["Cancelled"] = new("Application cancelled", "Application cancelled — {service} ({reference}).", " Note: {note}"),
            ["*"] = new("Application updated", "Application updated — {service} ({reference}).", " Note: {note}"),
        },
        ["ar"] = new()
        {
            ["Submitted"] = new("تم استلام الطلب", "تم استلام طلبك رقم {reference} لخدمة {service}.", ""),
            ["PendingPayment"] = new("مطلوب سداد الرسوم", "مطلوب سداد الرسوم — {service} ({reference}).", " ملاحظة: {note}"),
            ["UnderReview"] = new("الطلب قيد المراجعة", "الطلب قيد المراجعة — {service} ({reference}).", " ملاحظة: {note}"),
            ["ReturnedForCorrection"] = new("مطلوب إجراء: تعديل الطلب", "مطلوب إجراء: تعديل الطلب — {service} ({reference}).", " ملاحظة: {note}"),
            ["Approved"] = new("تمت الموافقة على الطلب", "تمت الموافقة على الطلب — {service} ({reference}).", " ملاحظة: {note}"),
            ["Rejected"] = new("تم رفض الطلب", "تم رفض الطلب — {service} ({reference}).", " ملاحظة: {note}"),
            ["Cancelled"] = new("تم إلغاء الطلب", "تم إلغاء الطلب — {service} ({reference}).", " ملاحظة: {note}"),
            ["*"] = new("تم تحديث الطلب", "تم تحديث الطلب — {service} ({reference}).", " ملاحظة: {note}"),
        },
    };

    /// <summary>Builds the message in every enabled language. <paramref name="statusName"/>: the process's own name for the status (the applicant's), used as the title.</summary>
    public static async Task<LocalizedMessage> ForAsync(
        string status, string reference, LocalizedText serviceName, string? note, LanguageSettings languages,
        INotificationTemplateSource templates, CancellationToken cancellationToken, IReadOnlyList<LocalizedText>? reasons = null,
        LocalizedText? statusName = null)
    {
        var titles = new Dictionary<string, string>();
        var bodies = new Dictionary<string, string>();

        foreach (var language in languages.Supported.Select(l => l.Code))
        {
            var fromDb = await templates.GetAsync(language, cancellationToken);
            var builtIn = Templates.GetValueOrDefault(language) ?? Templates.GetValueOrDefault(languages.Default) ?? Templates["en"];
            var fallback = builtIn.GetValueOrDefault(status) ?? builtIn["*"];

            string Pick(string part, string builtInText) =>
                fromDb.GetValueOrDefault($"status.{status}.{part}") ?? fromDb.GetValueOrDefault($"status.*.{part}") ?? builtInText;

            var service = serviceName.Get(language, languages.Fallbacks);
            var said = Said(language, note, reasons, languages);
            // A process's own status ("Awaiting site inspection") names the change better than the stage's standard title.
            titles[language] = statusName?.Get(language, languages.Fallbacks) is { Length: > 0 } named ? named : Pick("title", fallback.Title);
            var body = Fill(Pick("body", fallback.Body), reference, service, said);
            // UI texts are stored trimmed, so the suffix's leading space is added here rather than trusted to the template.
            bodies[language] = string.IsNullOrWhiteSpace(said) ? body : $"{body.TrimEnd()} {Fill(Pick("noteSuffix", fallback.NoteSuffix), reference, service, said).Trim()}";
        }

        return new LocalizedMessage(LocalizedText.From(titles), LocalizedText.From(bodies));
    }

    /// <summary>The officer's reasons (in this language) followed by their note: "Reason A; Reason B. Note".</summary>
    private static string? Said(string language, string? note, IReadOnlyList<LocalizedText>? reasons, LanguageSettings languages)
    {
        var labels = (reasons ?? []).Select(r => r.Get(language, languages.Fallbacks)).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        if (labels.Count == 0)
        {
            return note;
        }

        var list = string.Join(language == "ar" ? "؛ " : "; ", labels);
        return string.IsNullOrWhiteSpace(note) ? list : $"{list}. {note.Trim()}";
    }

    private static string Fill(string text, string reference, string service, string? note) =>
        text.Replace("{reference}", reference, StringComparison.Ordinal)
            .Replace("{service}", service, StringComparison.Ordinal)
            .Replace("{note}", note ?? string.Empty, StringComparison.Ordinal);
}
