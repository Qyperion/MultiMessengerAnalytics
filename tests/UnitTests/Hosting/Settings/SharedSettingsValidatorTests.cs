using AwesomeAssertions;

using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Auth.Settings;
using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Settings;

public class SharedSettingsValidatorTests
{
    [Fact]
    public void IsValidJwtSettings_WithValidSettings_ReturnsTrue()
    {
        // Arrange
        var settings = CreateJwtSettings();

        // Act
        var isValid = SharedSettingsValidator.IsValidJwtSettings(settings);

        // Assert
        isValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, "issuer", "12345678901234567890123456789012")]
    [InlineData(1, "", "12345678901234567890123456789012")]
    [InlineData(1, "issuer", "short-key")]
    public void IsValidJwtSettings_WithInvalidSettings_ReturnsFalse(int version, string issuer, string key)
    {
        // Arrange
        var settings = new JwtSettings
        {
            Version = version,
            Issuer = issuer,
            Key = key,
        };

        // Act
        var isValid = SharedSettingsValidator.IsValidJwtSettings(settings);

        // Assert
        isValid.Should().BeFalse();
    }

    [Fact]
    public void IsValidConversationProvidersSettings_WithProviderNames_ReturnsTrue()
    {
        // Arrange
        var settings = new ConversationProvidersSettings
        {
            EnabledConversationProviders = ["MultiMessengerAnalytics.ConversationProvider.Telegram"],
        };

        // Act
        var isValid = SharedSettingsValidator.IsValidConversationProvidersSettings(settings);

        // Assert
        isValid.Should().BeTrue();
    }

    [Fact]
    public void IsValidConversationProvidersSettings_WithEmptyProviders_ReturnsFalse()
    {
        // Arrange
        var settings = new ConversationProvidersSettings
        {
            EnabledConversationProviders = [],
        };

        // Act
        var isValid = SharedSettingsValidator.IsValidConversationProvidersSettings(settings);

        // Assert
        isValid.Should().BeFalse();
    }

    [Fact]
    public void IsValidConversationProvidersSettings_WithBlankProvider_ReturnsFalse()
    {
        // Arrange
        var settings = new ConversationProvidersSettings
        {
            EnabledConversationProviders = ["MultiMessengerAnalytics.ConversationProvider.Telegram", " "],
        };

        // Act
        var isValid = SharedSettingsValidator.IsValidConversationProvidersSettings(settings);

        // Assert
        isValid.Should().BeFalse();
    }

    [Fact]
    public void IsValidLoggerOptions_WithConsoleOnlyLogging_ReturnsTrue()
    {
        // Arrange
        var settings = CreateLoggerOptions(isEnabledFileLog: false, logFilePath: null!);

        // Act
        var isValid = SharedSettingsValidator.IsValidLoggerOptions(settings);

        // Assert
        isValid.Should().BeTrue();
    }

    [Fact]
    public void IsValidLoggerOptions_WithEnabledFileLoggingAndPath_ReturnsTrue()
    {
        // Arrange
        var settings = CreateLoggerOptions(isEnabledFileLog: true, logFilePath: "logs/app.log");

        // Act
        var isValid = SharedSettingsValidator.IsValidLoggerOptions(settings);

        // Assert
        isValid.Should().BeTrue();
    }

    [Fact]
    public void IsValidLoggerOptions_WithEnabledFileLoggingAndBlankPath_ReturnsFalse()
    {
        // Arrange
        var settings = CreateLoggerOptions(isEnabledFileLog: true, logFilePath: " ");

        // Act
        var isValid = SharedSettingsValidator.IsValidLoggerOptions(settings);

        // Assert
        isValid.Should().BeFalse();
    }

    private static JwtSettings CreateJwtSettings() =>
        new()
        {
            Version = 1,
            Issuer = "issuer",
            Key = "12345678901234567890123456789012",
        };

    private static LoggerOptions CreateLoggerOptions(bool isEnabledFileLog, string logFilePath) =>
        new()
        {
            GlobalLogMinimumLevel = "Information",
            ConsoleLogMinimumLevel = "Warning",
            FileLogMinimumLevel = "Error",
            IsEnabledFileLog = isEnabledFileLog,
            LogFilePath = logFilePath,
        };
}
