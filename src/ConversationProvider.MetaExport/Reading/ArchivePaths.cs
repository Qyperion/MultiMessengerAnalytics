using MultiMessengerAnalytics.ConversationProvider.FileImport;

using System.Collections.Frozen;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;

internal enum ArchiveEntryKind
{
    Other,
    ChatJson,
    ChatHtml,
}

/// <param name="Box">The folder of chats the chat lies in: the inbox, the requests and so on.</param>
/// <param name="Folder">The chat's folder name, unique within its box.</param>
/// <param name="Part">Meta splits a long chat into numbered files, the newest messages in the first.</param>
internal readonly record struct ChatFile(string Box, string Folder, int Part)
{
    public (string Box, string Folder) Thread => (Box, Folder);
}

/// <summary>Entries are told by the end of their path: older exports have the messages folder at the archive's root,
/// newer ones under a folder of the account's activity.</summary>
/// <param name="boxes">The folders of chats the export's reader knows, by name; a chat file in any other is no chat
/// to it.</param>
internal sealed partial class ArchivePaths(params IEnumerable<string> boxes)
{
    private readonly FrozenSet<string> _boxes = boxes.ToFrozenSet(StringComparer.Ordinal);

    public ArchiveEntryKind Classify(string entryName, out ChatFile chatFile)
    {
        chatFile = default;
        var match = ChatFilePath().Match(entryName);
        if (!match.Success
            || !int.TryParse(match.Groups["part"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var part)
            || !_boxes.TryGetValue(match.Groups["box"].Value, out var box))
        {
            return ArchiveEntryKind.Other;
        }

        chatFile = new ChatFile(box, match.Groups["folder"].Value, part);
        return match.Groups["format"].ValueSpan.SequenceEqual("json") ? ArchiveEntryKind.ChatJson : ArchiveEntryKind.ChatHtml;
    }

    /// <summary>The id that ends a chat's folder name, after a name and an underscore, or the whole name when it is
    /// digits alone. Since about 2022 it is digits; before, letters and digits, which are made into an id of digits as
    /// a name is.</summary>
    public static string? ChatIdOf(string folder)
    {
        if (ChatIdInFolder().Match(folder) is not { Success: true } match)
            return null;

        var id = match.Groups["id"].Value;
        return id.AsSpan().ContainsAnyExceptInRange('0', '9') ? ExportIds.Of(id) : id;
    }

    [GeneratedRegex(@"(?:^|/)messages/(?<box>[^/]+)/(?<folder>[^/]+)/message_(?<part>\d{1,9})\.(?<format>json|html)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ChatFilePath();

    [GeneratedRegex(@"(?:^(?<id>[0-9]+)|_(?<id>[A-Za-z0-9]+))$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ChatIdInFolder();
}
