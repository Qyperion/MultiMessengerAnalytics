namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;

public enum RateLimitingMode
{
    /// <summary>No throttling; every FLOOD_WAIT surfaces (FloodRetryThreshold 0).</summary>
    None = 0,

    /// <summary>No throttling; FloodRetryThreshold as set.</summary>
    Reactive = 1,

    /// <summary>Throttled before the wire; FloodRetryThreshold at least 30 seconds.</summary>
    Proactive = 2,
}
