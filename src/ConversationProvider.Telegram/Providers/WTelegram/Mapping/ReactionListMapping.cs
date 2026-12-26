using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Globalization;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public static class ReactionListMapping
{
    public static IReadOnlyList<DtoMessageReactor> MapReactors(IEnumerable<MessagePeerReaction> reactions)
    {
        if (reactions is null)
            return [];

        var reactors = new List<DtoMessageReactor>();
        foreach (var reaction in reactions)
        {
            if (reaction?.peer_id is not PeerUser peerUser)
                continue;

            reactors.Add(new DtoMessageReactor(
                Emoji: MessageMappingExtensions.GetReactionEmoji(reaction.reaction),
                IsCustomEmoji: reaction.reaction is ReactionCustomEmoji,
                UserId: peerUser.user_id.ToString(CultureInfo.InvariantCulture)));
        }

        return reactors;
    }
}
