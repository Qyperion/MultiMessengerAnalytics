using AwesomeAssertions;

using Microsoft.Extensions.Configuration;

using MultiMessengerAnalytics.ConversationProvider.Telegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram;

public class TelegramSettingsValidatorTests
{
    [Fact]
    public void TheShippedSettings_AreValid_AndWriteEveryLimitOfTheProactiveMode()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().AddJsonFile(Path.Combine(AppContext.BaseDirectory, "telegramSettings.json")).Build();

        // Act
        var settings = configuration.GetSection("TelegramApiConfiguration").Get<TelegramApiSettings>();

        // Assert
        settings.Should().NotBeNull();
        TelegramSettingsValidator.IsValidTelegramApiSettings(settings!).Should().BeTrue();
        settings!.RateLimiting.Should().BeEquivalentTo(new RateLimitingSettings
        {
            Mode = RateLimitingMode.Reactive,
            FloodRetryThresholdSeconds = 0,
            RequestsPerWindow = 30,
            WindowSizeSeconds = 31,
            MinDelayBetweenRequestsMs = 300,
        });
    }

    [Fact]
    public void TelegramConversationProviderInfo_DefaultInstance_ExposesTelegramMetadata()
    {
        // Arrange
        var info = new TelegramConversationProviderInfo();

        // Act
        var stringValues = info.GetType()
            .GetProperties()
            .Select(property => property.GetValue(info))
            .OfType<string>();

        // Assert
        stringValues.Should().Contain("Telegram");
        info.SignInTitle.Should().Be("Sign in with Telegram");
        info.ImportsFile.Should().BeFalse();
        stringValues.Should().Contain(value => value.StartsWith("data:image/png;base64,", StringComparison.Ordinal));
    }

    [Fact]
    public void IsValidTelegramApiSettings_CompleteSettings_ReturnsTrue()
    {
        // Arrange
        var settings = CreateValidSettings();

        // Act
        var isValid = TelegramSettingsValidator.IsValidTelegramApiSettings(settings);

        // Assert
        isValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, "hash")]
    [InlineData(-1, "hash")]
    [InlineData(1, "")]
    [InlineData(1, "   ")]
    public void IsValidTelegramApiSettings_MissingRequiredApiValues_ReturnsFalse(int apiId, string apiHash)
    {
        // Arrange
        var settings = CreateValidSettings();
        settings.ApiId = apiId;
        settings.ApiHash = apiHash;

        // Act
        var isValid = TelegramSettingsValidator.IsValidTelegramApiSettings(settings);

        // Assert
        isValid.Should().BeFalse();
    }

    [Fact]
    public void IsValidTelegramApiSettings_NullRateLimiting_ReturnsFalse()
    {
        // Arrange
        var settings = CreateValidSettings();
        settings.RateLimiting = null!;

        // Act
        var isValid = TelegramSettingsValidator.IsValidTelegramApiSettings(settings);

        // Assert
        isValid.Should().BeFalse();
    }

    [Fact]
    public void IsValidRateLimitingSettings_CompleteSettings_ReturnsTrue()
    {
        // Arrange
        var settings = CreateValidRateLimitingSettings();

        // Act
        var isValid = TelegramSettingsValidator.IsValidRateLimitingSettings(settings);

        // Assert
        isValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(-1, 1, 1, 0)]
    [InlineData(0, 0, 1, 0)]
    [InlineData(0, 1, 0, 0)]
    [InlineData(0, 1, 1, -1)]
    public void IsValidRateLimitingSettings_InvalidNumericValues_ReturnsFalse(
        int floodRetryThresholdSeconds,
        int requestsPerWindow,
        int windowSizeSeconds,
        int minDelayBetweenRequestsMs)
    {
        // Arrange
        var settings = new RateLimitingSettings
        {
            FloodRetryThresholdSeconds = floodRetryThresholdSeconds,
            RequestsPerWindow = requestsPerWindow,
            WindowSizeSeconds = windowSizeSeconds,
            MinDelayBetweenRequestsMs = minDelayBetweenRequestsMs,
        };

        // Act
        var isValid = TelegramSettingsValidator.IsValidRateLimitingSettings(settings);

        // Assert
        isValid.Should().BeFalse();
    }

    [Fact]
    public void IsValidRateLimitingSettings_InvalidMode_ReturnsFalse()
    {
        // Arrange
        var settings = CreateValidRateLimitingSettings();
        settings.Mode = (RateLimitingMode)999;

        // Act
        var isValid = TelegramSettingsValidator.IsValidRateLimitingSettings(settings);

        // Assert
        isValid.Should().BeFalse();
    }

    private static TelegramApiSettings CreateValidSettings()
    {
        return new TelegramApiSettings
        {
            ApiId = 1,
            ApiHash = "test-hash",
            RateLimiting = CreateValidRateLimitingSettings(),
        };
    }

    private static RateLimitingSettings CreateValidRateLimitingSettings()
    {
        return new RateLimitingSettings
        {
            FloodRetryThresholdSeconds = 0,
            RequestsPerWindow = 1,
            WindowSizeSeconds = 1,
            MinDelayBetweenRequestsMs = 0,
        };
    }
}
