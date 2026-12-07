using Dsp.Documents.Domain.Certificates;

namespace Dsp.Documents.Application.Certificates;

public interface ICertificateTemplateRepository
{
    Task<CertificateTemplate?> GetAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<CertificateTemplate>> ListAsync(CancellationToken cancellationToken);
    void Add(CertificateTemplate template);
}

public interface ICertificateRepository
{
    Task<Certificate?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> ExistsForCommandAsync(Guid commandId, CancellationToken cancellationToken);
    Task<Certificate?> GetByVerificationCodeAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<Certificate>> ListForItemAsync(Guid registryItemId, CancellationToken cancellationToken);
    /// <summary>Read-only query over all certificates, for lists.</summary>
    IQueryable<Certificate> Query();

    /// <summary>The citizen's personal certificates and those of organisations they represent.</summary>
    IQueryable<Certificate> QueryForOwner(string userId, IReadOnlyCollection<Guid> organizationIds);

    /// <summary>The next certificate number for the year, e.g. CRT-2026-000042 (a database sequence: unique, never reused).</summary>
    Task<string> NextNumberAsync(int year, CancellationToken cancellationToken);

    void Add(Certificate certificate);
}

/// <summary>Turns a filled-in layout into a PDF (headless browser: Gotenberg).</summary>
public interface IPdfRenderer
{
    Task<byte[]> RenderAsync(string html, PageOrientation orientation, CancellationToken cancellationToken);
}

public interface IQrCodes
{
    /// <summary>An inline SVG QR code for the text.</summary>
    string Svg(string text);
}

public sealed class CertificateOptions
{
    /// <summary>Public page certificates link to, e.g. "https://services.moet.gov.ae/verify"; the code is appended.</summary>
    public string VerifyBaseUrl { get; set; } = "http://localhost:5273/verify";
}
