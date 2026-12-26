using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public sealed class PeerNameResolver(IReadOnlyDictionary<long, User>? users, IReadOnlyDictionary<long, ChatBase>? chats)
{
    public static readonly PeerNameResolver Empty = new(users: null, chats: null);

    public string Resolve(Peer peer)
    {
        return peer switch
        {
            PeerUser peerUser when users?.TryGetValue(peerUser.user_id, out var user) == true => PersonName.Join(user.first_name, user.last_name),
            PeerChat peerChat when chats?.TryGetValue(peerChat.chat_id, out var chat) == true => chat.Title ?? string.Empty,
            PeerChannel peerChannel when chats?.TryGetValue(peerChannel.channel_id, out var channel) == true => channel.Title ?? string.Empty,
            _ => string.Empty,
        };
    }

    public string ResolveBot(long botId)
    {
        if (users?.TryGetValue(botId, out var bot) != true || bot is null)
            return string.Empty;

        return bot.MainUsername is { Length: > 0 } username ? "@" + username : PersonName.Join(bot.first_name, bot.last_name);
    }
}
