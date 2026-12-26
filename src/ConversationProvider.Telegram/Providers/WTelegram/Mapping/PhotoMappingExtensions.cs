using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Models;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public static class PhotoMappingExtensions
{
    extension(UserProfilePhoto? photo)
    {
        public DtoPhoto? ToUserProfilePhotoDto(long userId, long accessHash)
        {
            if (photo is null)
                return null;

            return new DtoPhoto
            {
                PhotoLocation = new WTelegramPhotoLocation(photo, userId, accessHash)
            };
        }
    }
}
