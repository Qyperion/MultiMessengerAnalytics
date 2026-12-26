namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;

public class TelegramApiSettings
{
    public int ApiId { get; set; }
    public string ApiHash { get; set; } = string.Empty;
    public RateLimitingSettings RateLimiting { get; set; } = new();
}
