using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>
/// Pages and rosters sit under the token of the import that read them, <c>import:&lt;token&gt;:…</c>: a new file
/// lands beside the data in use, and only the rows <c>meta</c> and <c>conversations</c>, written together, decide
/// which token each chat is read from.
/// </summary>
internal static class ExportCorpusKeys
{
    public const string Meta = "meta";
    public const string Conversations = "conversations";

    public const string ImportPrefix = "import:";
    private const string RosterPrefix = "roster:";
    private const string PagePrefix = "page:";
    private const char Separator = ':';

    // Stored, like the keys: a kept corpus is read by this size and a chat's content stamp is made of its pages, so it
    // does not follow the page a provider serves messages by, and another value needs a new schema version.
    public const int MessagesPerPage = 100;

    /// <summary>How many pages a chat of <paramref name="messagesCount"/> rows is written in: none for an empty one.</summary>
    public static int PagesOf(int messagesCount) => (messagesCount + MessagesPerPage - 1) / MessagesPerPage;

    /// <summary>Starts with the second it was issued at, so rows of an import still being read can be told from
    /// those of one long abandoned.</summary>
    public static string NewToken(DateTimeOffset issuedAt) =>
        issuedAt.ToUnixTimeSeconds().ToString("x8", CultureInfo.InvariantCulture) + Guid.NewGuid().ToString("N")[..8];

    public static DateTimeOffset? IssuedAt(string token) =>
        token.Length >= 8 && long.TryParse(token.AsSpan(0, 8), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;

    /// <summary>Every row of one import.</summary>
    public static string Import(string token) => ImportPrefix + token + Separator;

    public static string Roster(string token, string chatId) => Import(token) + RosterPrefix + chatId;

    // The kind is part of the key: a group and a channel can carry the same numeric id.
    public static string Page(string token, ConversationKind kind, string conversationId, int pageIndex) =>
        ChatPages(token, kind, conversationId) + pageIndex.ToString(CultureInfo.InvariantCulture);

    /// <summary>The trailing separator keeps the chat <c>12</c> from taking the pages of <c>123</c> with it.</summary>
    public static string ChatPages(string token, ConversationKind kind, string conversationId) =>
        Import(token) + PagePrefix + KindToken(kind) + Separator + conversationId + Separator;

    public static ConversationKind KindOf(DtoInputPeerType peerType) => peerType switch
    {
        DtoInputPeerType.Chat or DtoInputPeerType.Supergroup => ConversationKind.Group,
        DtoInputPeerType.Channel => ConversationKind.Channel,
        _ => ConversationKind.Private,
    };

    /// <returns>False for a key that is not a page or a roster of an import.</returns>
    public static bool TryParseChatRow(string key, out ExportCorpusRow row)
    {
        row = default;
        var parts = key.Split(Separator);
        if (parts.Length <= 2 || parts[0] + Separator != ImportPrefix)
            return false;

        var token = parts[1];
        switch (parts.AsSpan(2))
        {
            case [var roster, var chatId] when roster + Separator == RosterPrefix && chatId.Length > 0:
                row = new ExportCorpusRow(new ExportCorpusChatKey(ConversationKind.Group, chatId, token), IsRoster: true);
                return true;
            case [var page, var kind, var chatId, _] when page + Separator == PagePrefix && chatId.Length > 0 && TryParseKind(kind, out var parsedKind):
                row = new ExportCorpusRow(new ExportCorpusChatKey(parsedKind, chatId, token), IsRoster: false);
                return true;
            default:
                return false;
        }
    }

    private static string KindToken(ConversationKind kind) => kind switch
    {
        ConversationKind.Group => "group",
        ConversationKind.Channel => "channel",
        _ => "private",
    };

    private static bool TryParseKind(string token, out ConversationKind kind)
    {
        (var known, kind) = token switch
        {
            "private" => (true, ConversationKind.Private),
            "group" => (true, ConversationKind.Group),
            "channel" => (true, ConversationKind.Channel),
            _ => (false, default),
        };
        return known;
    }
}

internal readonly record struct ExportCorpusChatKey(ConversationKind Kind, string ChatId, string Token);

internal readonly record struct ExportCorpusRow(ExportCorpusChatKey Chat, bool IsRoster);
