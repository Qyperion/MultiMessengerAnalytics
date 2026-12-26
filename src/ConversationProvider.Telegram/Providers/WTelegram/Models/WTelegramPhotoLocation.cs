using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Models;

public class WTelegramPhotoLocation(UserProfilePhoto profilePhoto, long userId, long accessHash) : IPhotoLocation
{
    public UserProfilePhoto ProfilePhoto { get; } = profilePhoto;
    public long UserId { get; } = userId;
    public long AccessHash { get; } = accessHash;
}
