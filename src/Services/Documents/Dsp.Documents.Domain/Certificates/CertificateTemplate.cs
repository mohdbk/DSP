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

    public static Result<CertificateTemplate> Create(string code, LocalizedText name, string html, PageOrientation orientation, string actor, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 64 || !CodePattern().IsMatch(code))
        {
            return Error.Validation("Certificates.InvalidTemplate", "Use lower-case letters, digits and dashes.", new Dictionary<string, string[]> { ["code"] = ["Invalid code."] });
        }

        var template = new CertificateTemplate { Id = code, IsActive = true };
        var updated = template.Update(name, html, orientation, actor, now);
        return updated.IsFailure ? updated.Error : template;
    }

    public Result Update(LocalizedText name, string html, PageOrientation orientation, string actor, DateTimeOffset now)
    {
        var errors = new Dictionary<string, string[]>();
        if (name is null || name.IsEmpty) errors["name"] = ["A name is required."];
        if (string.IsNullOrWhiteSpace(html) || html.Length > MaxHtmlLength) errors["html"] = [$"The layout is required (at most {MaxHtmlLength / 1000} KB)."];
        else if (Unsafe().Match(html) is { Success: true } bad)
            errors["html"] = [$"Not allowed in a certificate layout: \"{bad.Value.Trim()}\". Use inline styles and data: images; scripts and external resources are refused."];
        else if (TemplateRenderer.UnknownPlaceholders(html) is { Count: > 0 } unknown)
            errors["html"] = [$"Unknown placeholders: {string.Join(", ", unknown.Select(p => "{{" + p + "}}"))}."];
        if (!Enum.IsDefined(orientation)) errors["orientation"] = ["Portrait or landscape."];
        if (errors.Count > 0)
        {
            return Error.Validation("Certificates.InvalidTemplate", "The certificate layout is invalid.", errors);
        }

        (Name, Html, Orientation, UpdatedAt, UpdatedBy) = (name!, html, orientation, now, actor);
        Version++;
        return Result.Success();
    }

    public void SetActive(bool active, string actor, DateTimeOffset now) => (IsActive, UpdatedAt, UpdatedBy) = (active, now, actor);
}
