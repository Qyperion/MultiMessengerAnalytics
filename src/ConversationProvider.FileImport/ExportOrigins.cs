using System.Collections.Frozen;
using System.Text;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>What tells each messenger's export at a glance, so the reader of one can turn down another's file with that
/// messenger's name instead of finding no chat in it. A name here is the messenger's name its provider shows.</summary>
public static class ExportOrigins
{
    private const string InstagramActivity = "your_instagram_activity";

    // The root folder of a Facebook account's export, Messenger's chats among it, by the names it had from 2023 on;
    // before, it was "messages", as Instagram's was.
    private static readonly FrozenSet<string> FacebookActivityFolders =
        new[] { "your_facebook_activity", "your_activity_across_facebook" }.ToFrozenSet(StringComparer.Ordinal);

    private const string TelegramDesktopFile = "result.json";
    private const string SignalFile = "main.jsonl";

    /// <summary>The folder at the archive's root an entry lies in; null for an entry at the root.</summary>
    public static string? TopFolderOf(string entryName) =>
        entryName.IndexOf('/', StringComparison.Ordinal) is > 0 and var slash ? entryName[..slash] : null;

    public static bool IsInstagramActivity(string? topFolder) => string.Equals(topFolder, InstagramActivity, StringComparison.Ordinal);

    public static bool IsFacebookActivity(string? topFolder) => topFolder is not null && FacebookActivityFolders.Contains(topFolder);

    /// <returns>The messenger whose export holds the entry at its root; null for an entry no other export is told by.</returns>
    public static string? MessengerOfEntry(string entryName) => entryName switch
    {
        TelegramDesktopFile => "Telegram",
        SignalFile => "Signal",
        _ when IsInstagramActivity(TopFolderOf(entryName)) => "Instagram",
        _ when IsFacebookActivity(TopFolderOf(entryName)) => "Facebook Messenger",
        _ => null,
    };

    /// <summary>Telegram Desktop's <c>result.json</c> and Signal's <c>main.jsonl</c> are text too, but JSON.</summary>
    /// <param name="start">The first bytes of a file of text.</param>
    public static string? MessengerOfText(ReadOnlySpan<byte> start)
    {
        var text = Encoding.UTF8.GetString(start).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        if (!text.StartsWith('{'))
            return null;

        if (text.Contains("\"backupTimeMs\"", StringComparison.Ordinal))
            return "Signal";

        return text.Contains("\"messages\"", StringComparison.Ordinal) || text.Contains("\"chats\"", StringComparison.Ordinal)
            ? "Telegram"
            : null;
    }
}
