namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;

/// <summary>Bound from the <c>RateLimiting</c> section of <c>telegramSettings.json</c>, the one place its values are
/// written: none has a default of its own here, and <see cref="TelegramSettingsValidator"/> turns down a section
/// without a window and the requests it allows.</summary>
public class RateLimitingSettings
{
    public RateLimitingMode Mode { get; set; }

    /// <summary>Keep it 0: otherwise WTelegramClient retries a refused photo forever (endless short FLOOD_WAITs).
    /// Proactive mode raises it to at least 30 seconds; None ignores it.</summary>
    public int FloodRetryThresholdSeconds { get; set; }

    // Consulted in Proactive mode only; the values aim to stay safely below Telegram's documented per-user limits.
    public int RequestsPerWindow { get; set; }
    public int WindowSizeSeconds { get; set; }
    public int MinDelayBetweenRequestsMs { get; set; }
}
