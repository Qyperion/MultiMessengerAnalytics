using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Models;

public class WTelegramChatPhotoLocation(ChatPhoto photo) : IPhotoLocation
{
    public ChatPhoto Photo { get; } = photo;
}
