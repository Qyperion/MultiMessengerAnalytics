using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram;

public class TelegramConversationProvider : ConversationProviderBase<TelegramConversationProviderInfo, WTelegramProviderFactory>
{
    private const string TelegramApiOptionsSection = "TelegramApiConfiguration";

    protected override void ConfigureProviderServices(IServiceCollection services)
    {
        var configuration = new ConfigurationBuilder().AddJsonFile("telegramSettings.json").Build();

        services.AddOptions<TelegramApiSettings>()
            .Bind(configuration.GetSection(TelegramApiOptionsSection))
            .Validate(TelegramSettingsValidator.IsValidTelegramApiSettings, $"{TelegramApiOptionsSection} requires ApiId, ApiHash, and valid rate limiting settings.")
            .ValidateOnStart();

        services.AddSingleton(provider => provider.GetRequiredService<IOptions<TelegramApiSettings>>().Value);
    }
}
