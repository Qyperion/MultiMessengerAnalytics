namespace MultiMessengerAnalytics.ConversationProvider.Telegram;

public class TelegramConversationProviderInfo() : ConversationProviderInfoBase(
    Name, MessengerDisplayName, "telegram.png", "Phone number and the code Telegram sends to your app. Always up to date.",
    acceptsOwnApiCredentials: true)
{
    public const string MessengerDisplayName = "Telegram";

    // Stored in each session as its provider, so the value never changes.
    public const string Name = "Telegram";
}
