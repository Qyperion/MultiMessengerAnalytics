using MultiMessengerAnalytics.Infrastructure.Auth.Settings;
using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

namespace MultiMessengerAnalytics.Hosting.Settings;

internal static class SharedSettingsValidator
{
    // HMAC-SHA256 signs the tokens, which takes a key of at least 256 bits.
    internal const int MinJwtKeyLength = 32;

    internal static string InvalidJwtSettingsMessage { get; } =
        $"JwtConfiguration requires Version > 0, Issuer, and Key length >= {MinJwtKeyLength} characters";

    internal static bool IsValidJwtSettings(JwtSettings settings)
    {
        return settings is not null
            && settings.Version > 0
            && !string.IsNullOrWhiteSpace(settings.Issuer)
            && !string.IsNullOrWhiteSpace(settings.Key)
            && settings.Key.Length >= MinJwtKeyLength;
    }

    internal static bool IsValidConversationProvidersSettings(ConversationProvidersSettings settings)
    {
        return settings?.EnabledConversationProviders is { Count: > 0 }
            && settings.EnabledConversationProviders.All(provider => !string.IsNullOrWhiteSpace(provider));
    }

    internal static bool IsValidLoggerOptions(LoggerOptions settings)
    {
        return settings is not null
            && LoggerConfigurationBuilder.IsLogLevel(settings.GlobalLogMinimumLevel)
            && LoggerConfigurationBuilder.IsLogLevel(settings.ConsoleLogMinimumLevel)
            && LoggerConfigurationBuilder.IsLogLevel(settings.FileLogMinimumLevel)
            && (!settings.IsEnabledFileLog || !string.IsNullOrWhiteSpace(settings.LogFilePath));
    }
}
