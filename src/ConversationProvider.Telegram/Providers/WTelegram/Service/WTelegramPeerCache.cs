using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

/// <summary>Calls run in parallel through the rate limiter, so every access goes through the lock.</summary>
internal sealed class WTelegramPeerCache
{
    private readonly Dictionary<long, ChatBase> _chats = [];
    private readonly Lock _lock = new();

    // Only chats are read back, so the users go to a throwaway map instead of piling up for the client's lifetime.
    public void Remember(IPeerResolver response)
    {
        lock (_lock)
            response.CollectUsersChats(new Dictionary<long, User>(), _chats);
    }

    public ChatBase? TryGetChat(long id)
    {
        lock (_lock)
            return _chats.TryGetValue(id, out var chat) ? chat : null;
    }

    /// <summary>The group that says of itself that it became the supergroup.</summary>
    public Chat? TryGetFormerChatOf(long supergroupId)
    {
        lock (_lock)
            return _chats.Values.OfType<Chat>().FirstOrDefault(chat => chat.migrated_to is { ChannelId: var id } && id == supergroupId);
    }
}
