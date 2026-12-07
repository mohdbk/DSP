using System.Text.RegularExpressions;
using Dsp.Platform.Domain;
using Dsp.Platform.Domain.Localization;

namespace Dsp.Documents.Domain.Certificates;

public enum PageOrientation
{
    Portrait,
    Landscape,
}

/// <summary>
/// A certificate layout, edited in the back office: self-contained HTML (inline styles, images as data: URIs) with
/// placeholders such as <c>{{application.referenceNumber}}</c>, <c>{{item.expiresAt|date}}</c> and <c>{{qr}}</c> (see
/// <see cref="TemplateRenderer"/>). Scripts, event handlers, frames and external resources are refused: the HTML is
/// rendered by a headless browser on the server.
/// </summary>
public sealed partial class CertificateTemplate : AggregateRoot<string>
{
    public const int MaxHtmlLength = 400_000;

    private CertificateTemplate() { } // EF Core

    public LocalizedText Name { get; private set; } = null!;
    public string Html { get; private set; } = null!;
    public PageOrientation Orientation { get; private set; }

    /// <summary>Incremented on every change; issued certificates record the version they were made from.</summary>
    public int Version { get; private set; }

    public bool IsActive { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedBy { get; private set; } = null!;

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$")]
    public static partial Regex CodePattern();

    [GeneratedRegex(@"<\s*(script|iframe|frame|object|embed|link|base|form)\b|<\s*meta\b(?![^>]*\bcharset\s*=)|http-equiv|\bon[a-z]+\s*=|javascript:|@import|\b(src|href|srcset|action|poster|data)\s*=\s*[""']?\s*(https?:|//|file:)|url\(\s*[""']?\s*(https?:|//|file:)",
        RegexOptions.IgnoreCase)]
    private static partial Regex Unsafe();

    public static Result<CertificateTemplate> Create(string code, LocalizedText name, string html, PageOrientation orientation, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 64 || !CodePattern().IsMatch(code))
        {
            return Error.Invalid("Certificates.InvalidTemplate", "code", Message.Of("certificate.code", "Use lower-case letters, digits and dashes (at most 64 characters)."));
        }

        var template = new CertificateTemplate { Id = code, IsActive = true };
        var updated = template.Update(name, html, orientation, actor, now, requiredLanguages);
        return updated.IsFailure ? updated.Error : template;
    }

    public Result Update(LocalizedText name, string html, PageOrientation orientation, string actor, DateTimeOffset now, IReadOnlyCollection<string>? requiredLanguages = null)
    {
        var errors = new FieldErrors();
        errors.RequireText("name", name, requiredLanguages);
        if (string.IsNullOrWhiteSpace(html) || html.Length > MaxHtmlLength) errors.Add("html", "certificate.html", "Add the layout (at most {{kb}} KB).", ("kb", MaxHtmlLength / 1000));
        else if (Unsafe().Match(html) is { Success: true } bad)
            errors.Add("html", "certificate.unsafe", "Not allowed in a certificate layout: \"{{found}}\". Use inline styles and data: images; scripts and outside files are refused.", ("found", bad.Value.Trim()));
        else if (TemplateRenderer.UnknownPlaceholders(html) is { Count: > 0 } unknown)
            errors.Add("html", "certificate.placeholders", "These placeholders do not exist: {{names}}.", ("names", string.Join(", ", unknown)));
        if (!Enum.IsDefined(orientation)) errors.Add("orientation", "certificate.orientation", "Choose portrait or landscape.");
        if (errors.Any)
        {
            return errors.ToError("Certificates.InvalidTemplate");
        }

        (Name, Html, Orientation, UpdatedAt, UpdatedBy) = (name!, html, orientation, now, actor);
        Version++;
        return Result.Success();
    }

    public void SetActive(bool active, string actor, DateTimeOffset now) => (IsActive, UpdatedAt, UpdatedBy) = (active, now, actor);
}
