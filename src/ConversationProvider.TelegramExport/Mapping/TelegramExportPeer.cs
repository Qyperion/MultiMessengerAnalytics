namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;

/// <summary>The export writes a peer as its kind glued to its id: <c>user123</c>, <c>channel456</c>.</summary>
internal static class TelegramExportPeer
{
    private const string UserPrefix = "user";
    private const string BasicGroupPrefix = "chat";
    private const string ChannelPrefix = "channel";

    /// <summary>The chat itself as a peer; Telegram keeps a supergroup as a channel. Null for a chat of an unknown type.</summary>
    public static string? OfChat(TelegramExportChatType chatType, string chatId) => chatType switch
    {
        TelegramExportChatType.Personal or TelegramExportChatType.Bot or TelegramExportChatType.SavedMessages => UserPrefix + chatId,
        TelegramExportChatType.Group => BasicGroupPrefix + chatId,
        TelegramExportChatType.Channel or TelegramExportChatType.Supergroup => ChannelPrefix + chatId,
        _ => null,
    };

    public static bool IsUser(string? peer) => peer?.StartsWith(UserPrefix, StringComparison.Ordinal) == true;

    public static string IdOf(string? peer)
    {
        if (string.IsNullOrEmpty(peer))
            return string.Empty;

        var idStart = peer.AsSpan().IndexOfAnyInRange('0', '9');
        return idStart < 0 ? string.Empty : peer[idStart..];
    }

    public static string UserIdOf(string? peer) => IsUser(peer) ? IdOf(peer) : string.Empty;
}
