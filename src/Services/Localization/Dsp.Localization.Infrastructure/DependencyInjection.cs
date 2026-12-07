using Dsp.Localization.Application;
using Dsp.Localization.Infrastructure.Persistence;
using Dsp.Platform.Infrastructure.Messaging;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dsp.Localization.Infrastructure;

public static class DependencyInjection
{
    public const string DatabaseResource = "localization-db";

    public static IHostApplicationBuilder AddLocalizationInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddDspSqlServer<LocalizationDbContext>(DatabaseResource);
        builder.AddDspMessaging<LocalizationDbContext>("localization");
        builder.Services.AddScoped<ILanguageRepository, LanguageRepository>();
        builder.Services.AddScoped<ITranslationRepository, TranslationRepository>();
        builder.Services.AddScoped<ICurrencyRepository, CurrencyRepository>();
        return builder;
    }
}
