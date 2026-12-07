using Dsp.Content.Domain.Media;
using Dsp.Content.Domain.Slides;

namespace Dsp.Content.Application.Abstractions;

public interface IMediaRepository
{
    Task<MediaAsset?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<MediaAsset>> ListAsync(MediaKind? kind, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, MediaAsset>> GetManyAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
    void Add(MediaAsset media);
    void Remove(MediaAsset media);
}

public interface IHeroSlideRepository
{
    Task<HeroSlide?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<HeroSlide>> ListAsync(CancellationToken cancellationToken);
    Task<bool> AnyReferencesAsync(Guid mediaId, CancellationToken cancellationToken);
    void Add(HeroSlide slide);
    void Remove(HeroSlide slide);
}

/// <summary>Object storage for media bytes (S3-compatible).</summary>
public interface IMediaStorage
{
    Task UploadAsync(string key, Stream content, long size, string contentType, CancellationToken cancellationToken);

    /// <summary>Opens the object (or one byte range of it) as a stream without buffering it in memory.</summary>
    Task<Stream> OpenReadAsync(string key, ByteRange? range, CancellationToken cancellationToken);

    Task DeleteAsync(string key, CancellationToken cancellationToken);
}
