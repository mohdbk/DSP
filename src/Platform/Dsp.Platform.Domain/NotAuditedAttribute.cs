namespace Dsp.Platform.Domain;

/// <summary>
/// Changes to this type are not written to the audit log: derived data rebuilt from other records (search indexes) and the
/// audit log itself.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class NotAuditedAttribute : Attribute;
