using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Globalization;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public static class MessageAuthorMapping
{
    /// <summary>The way a client asks for a person it has seen only in a chat; null for an id that is not Telegram's.</summary>
    public static InputUserFromMessage? ToInputUser(InputPeer chat, int messageId, string authorId) =>
        long.TryParse(authorId, CultureInfo.InvariantCulture, out var userId)
            ? new InputUserFromMessage { peer = chat, msg_id = messageId, user_id = userId }
            : null;

    public static IReadOnlyList<DtoUser> Named(IEnumerable<UserBase> users) =>
        [.. users.OfType<User>().Select(user => user.ToGroupPerson()).OfType<DtoUser>()];
}
