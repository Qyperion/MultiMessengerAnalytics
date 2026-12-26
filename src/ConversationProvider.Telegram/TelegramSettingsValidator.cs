using MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram;

public static class TelegramSettingsValidator
{
    public static bool IsValidTelegramApiSettings(TelegramApiSettings settings)
    {
        return settings is not null
            && settings.ApiId > 0
            && !string.IsNullOrWhiteSpace(settings.ApiHash)
            && IsValidRateLimitingSettings(settings.RateLimiting);
    }

    public static bool IsValidRateLimitingSettings(RateLimitingSettings settings)
    {
        return settings is not null
            && Enum.IsDefined(settings.Mode)
            && settings.FloodRetryThresholdSeconds >= 0
            && settings.RequestsPerWindow > 0
            && settings.WindowSizeSeconds > 0
            && settings.MinDelayBetweenRequestsMs >= 0;
    }
}
