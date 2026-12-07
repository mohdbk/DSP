using System.Security.Cryptography;
using Dsp.Content.Application.Abstractions;
using Dsp.Content.Domain.Media;
using Dsp.Content.Domain.Slides;
using Dsp.Content.Infrastructure.Storage;
using Dsp.Platform.Domain.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dsp.Content.Infrastructure.Persistence;

/// <summary>Development seed: the hero videos from deploy/seed-media/hero (MP4 + poster; optional WebM). Store those files with Git LFS.</summary>
public static class ContentSeeder
{
    private sealed record SeedSlide(string Name, LocalizedText Title, LocalizedText Subtitle, LocalizedText Alt, CallToAction? Cta);

    private static readonly CallToAction BrowseServices = new(LocalizedText.Of(("en", "Browse services"), ("ar", "تصفّح الخدمات")), "/services");

    private static readonly SeedSlide[] Slides =
    [
        new("hero-01",
            LocalizedText.Of(("en", "Government services, wherever you are"), ("ar", "خدمات حكومية أينما كنت")),
            LocalizedText.Of(("en", "Apply, pay and track your applications online — any time."), ("ar", "قدّم طلباتك وادفع رسومك وتابعها إلكترونياً في أي وقت.")),
            LocalizedText.Of(("en", "Aerial drone footage flying over modern architecture in Dubai"), ("ar", "لقطات جوية بطائرة مسيّرة فوق مبانٍ عصرية في دبي")),
            BrowseServices),
        new("hero-02",
            LocalizedText.Of(("en", "A growing economy, open for business"), ("ar", "اقتصاد متنامٍ ومنفتح على الأعمال")),
            LocalizedText.Of(("en", "Register companies, trademarks and licences online."), ("ar", "سجّل الشركات والعلامات التجارية والرخص إلكترونياً.")),
            LocalizedText.Of(("en", "The Dubai skyline and Burj Khalifa at night above Sheikh Zayed Road"), ("ar", "أفق دبي وبرج خليفة ليلاً فوق شارع الشيخ زايد")),
            BrowseServices),
        new("hero-03",
            LocalizedText.Of(("en", "Built for the future"), ("ar", "مصمَّمة للمستقبل")),
            LocalizedText.Of(("en", "Digital services designed around you."), ("ar", "خدمات رقمية مصمَّمة حولك.")),
            LocalizedText.Of(("en", "The Museum of the Future beside Sheikh Zayed Road on a sunny day"), ("ar", "متحف المستقبل بجوار شارع الشيخ زايد في يوم مشمس")),
            null),
        new("hero-04",
            LocalizedText.Of(("en", "More than 100 services in one place"), ("ar", "أكثر من 100 خدمة في مكان واحد")),
            LocalizedText.Of(("en", "From the Ministry of Economy and Tourism."), ("ar", "من وزارة الاقتصاد والسياحة.")),
            LocalizedText.Of(("en", "The Dubai skyline and Burj Khalifa under dramatic storm clouds over the water"), ("ar", "أفق دبي وبرج خليفة تحت غيوم عاصفة فوق الماء")),
            BrowseServices),
    ];

    public static async Task SeedAsync(ContentDbContext db, IMediaStorage storage, ContentOptions options, string contentRoot, ILogger logger, CancellationToken cancellationToken)
    {
        if (await db.HeroSlides.AnyAsync(cancellationToken))
        {
            return;
        }

        var folder = ResolveFolder(options.SeedMediaPath, contentRoot);
        if (folder is null)
        {
            logger.LogWarning("Seed media folder (deploy/seed-media) not found; hero slides were not seeded");
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var order = 0;
        foreach (var seed in Slides)
        {
            var webm = await UploadAsync(Path.Combine(folder, "hero", $"{seed.Name}.webm"), "video/webm", MediaKind.Video);
            var mp4 = await UploadAsync(Path.Combine(folder, "hero", $"{seed.Name}.mp4"), "video/mp4", MediaKind.Video);
            var poster = await UploadAsync(Path.Combine(folder, "hero", $"{seed.Name}-poster.webp"), "image/webp", MediaKind.Image);
            if (mp4 is null || poster is null)
            {
                logger.LogWarning("Seed media for {Slide} is missing; skipped", seed.Name);
                continue;
            }

            var data = new HeroSlideData(MediaKind.Video, new[] { webm, mp4 }.OfType<Guid>().ToList(), poster, null,
                seed.Title, seed.Subtitle, seed.Alt, seed.Cta, null, null, null, IsActive: true);
            db.HeroSlides.Add(HeroSlide.Create(data, order++, ["ar", "en"], "seed", now).Value);
        }

        await db.SaveChangesAsync(cancellationToken);

        async Task<Guid?> UploadAsync(string path, string contentType, MediaKind kind)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            await using var file = File.OpenRead(path);
            var sha = Convert.ToHexString(await SHA256.HashDataAsync(file, cancellationToken)).ToLowerInvariant();
            file.Position = 0;
            var asset = MediaAsset.Create(kind, Path.GetFileName(path), contentType, file.Length, sha, "seed", now);
            await storage.UploadAsync(asset.StorageKey, file, file.Length, contentType, cancellationToken);
            db.Media.Add(asset);
            return asset.Id;
        }
    }

    private static string? ResolveFolder(string configured, string contentRoot)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Directory.Exists(configured) ? configured : null;
        }

        for (var dir = new DirectoryInfo(contentRoot); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "deploy", "seed-media");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
