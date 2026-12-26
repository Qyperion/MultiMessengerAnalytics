using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>
/// The photos of each album. A line announces an album — a phone's author with no text, Web's
/// <c>&lt;… (album)&gt;</c> — and its photos follow as messages of their own; how many, the file does not say. So an
/// album takes every media message of its author right after the line, in the line's minute on a phone and its second
/// on Web, and ends at the first entry that is not one.
/// </summary>
internal sealed class WhatsAppAlbums
{
    private readonly Dictionary<int, int> _firstItems;

    private WhatsAppAlbums(Dictionary<int, int> firstItems) => _firstItems = firstItems;

    /// <summary>The first photo of the album the entry at <paramref name="entryIndex"/> belongs to: the album's own
    /// for all of them.</summary>
    public int? FirstItemOf(int entryIndex) => _firstItems.TryGetValue(entryIndex, out var first) ? first : null;

    public static WhatsAppAlbums Of(WhatsAppChat chat)
    {
        var firstItems = new Dictionary<int, int>();
        var isToTheSecond = chat.Source == WhatsAppSource.Web;
        for (var at = 0; at < chat.Entries.Count; at++)
        {
            if (chat.Entries[at] is not { Kind: WhatsAppEntryKind.AlbumWrapper } wrapper)
                continue;

            var first = at + 1;
            var item = first;
            while (item < chat.Entries.Count && IsItemOf(chat.Entries[item], wrapper, isToTheSecond))
                firstItems[item++] = first;

            at = item - 1;
        }

        return new WhatsAppAlbums(firstItems);
    }

    private static bool IsItemOf(WhatsAppEntry entry, WhatsAppEntry wrapper, bool isToTheSecond) =>
        entry is { Kind: WhatsAppEntryKind.Message, Media: not WhatsAppMedia.None }
        && string.Equals(entry.Author, wrapper.Author, StringComparison.Ordinal)
        && TruncatedTo(entry.Time, isToTheSecond) == TruncatedTo(wrapper.Time, isToTheSecond);

    private static DateTime TruncatedTo(DateTime time, bool isToTheSecond) =>
        new(time.Ticks - (time.Ticks % (isToTheSecond ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMinute)), time.Kind);
}
