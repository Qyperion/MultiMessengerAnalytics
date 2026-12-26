using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Globalization;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public static class UserMappingExtensions
{
    extension(User? model)
    {
        public DtoUser? ToDtoUser()
        {
            if (model is null)
                return null;

            return new DtoUser
            {
                Id = model.id.ToString(CultureInfo.InvariantCulture),
                IsBot = model.IsBot,
                FirstName = model.first_name ?? string.Empty,
                LastName = model.last_name ?? string.Empty,
                UserName = model.IsActive ? (model.MainUsername ?? string.Empty) : string.Empty,
                Phone = model.phone ?? string.Empty,
                Photo = model.photo?.ToUserProfilePhotoDto(model.id, model.access_hash),
                AccessHash = model.access_hash.ToString(CultureInfo.InvariantCulture),
            };
        }

        /// <summary>As the group itself shows the person: Telegram strips a deleted account of its name.</summary>
        public DtoUser? ToGroupPerson()
        {
            var person = model.ToDtoUser();
            return model?.flags.HasFlag(User.Flags.deleted) == true
                ? person! with { FirstName = DtoUser.DeletedAccountName, LastName = string.Empty }
                : person;
        }
    }
}
