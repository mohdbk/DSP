namespace Dsp.Contracts.Localization;

/// <summary>Languages were added, enabled/disabled, or their required/default flags changed.</summary>
public sealed record LanguagesChanged(DateTimeOffset ChangedAt);

/// <summary>Translations in a namespace ("shared", "portal", "backoffice", "notifications") changed.</summary>
public sealed record TranslationsChanged(string Namespace, DateTimeOffset ChangedAt);
