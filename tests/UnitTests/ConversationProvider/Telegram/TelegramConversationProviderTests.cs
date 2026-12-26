using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Telegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram;

public class TelegramConversationProviderTests
{
    [Fact]
    public void ConfigureServices_GivesTheFactoryTheShippedSettings()
    {
        // Arrange
        var services = new ServiceCollection().AddSingleton<IApiCallRecorder>(new RecordingApiCallRecorder());

        // Act
        new TelegramConversationProvider().ConfigureServices(services);

        // Assert
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IDataProviderFactory>().Should().BeOfType<WTelegramProviderFactory>()
            .Which.ProviderName.Should().Be(TelegramConversationProviderInfo.Name);
        var settings = provider.GetRequiredService<TelegramApiSettings>();
        settings.Should().BeSameAs(provider.GetRequiredService<IOptions<TelegramApiSettings>>().Value);
        TelegramSettingsValidator.IsValidTelegramApiSettings(settings).Should().BeTrue();
    }
}
