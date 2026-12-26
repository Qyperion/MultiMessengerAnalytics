using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.Extensions;

public static class PhotoExtensions
{
    extension(IHasPhoto owner)
    {
        public void SetPhoto(string? photoSrc, bool overwriteIfExists = false)
        {
            if (string.IsNullOrEmpty(photoSrc))
                return;

            owner.Photo ??= new DtoPhoto();
            if (owner.Photo.PhotoSrc is null || overwriteIfExists)
                owner.Photo.PhotoSrc = photoSrc;
        }
    }
}
