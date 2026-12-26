using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>
/// What each reply of a Web chat answers. <c>chat.md</c> mirrors <c>chat.txt</c> line for line and quotes the
/// message a reply answers by its author and text — no id — so the reply links to the nearest earlier message of that
/// author with that text, or, of a text of several lines, with the first of them; a quote that names a kind of media in a word of a
/// known language links to that author's nearest earlier media of the kind, with the caption the quote gives. A quote
/// nothing matches leaves its reply unlinked. A <c>chat.md</c> whose lines do not mirror the text's — another count,
/// another minute or author — names no reply at all, and the chat then does not tell replies.
/// </summary>
internal sealed class WhatsAppReplies
{
    // A reply answers a recent message; a quote of a text that starts many messages is looked for this far back.
    private const int MaxLookBack = 5000;

    private const char Ellipsis = '…';

    private readonly Dictionary<int, int> _targets;

    private WhatsAppReplies(bool isRead, Dictionary<int, int> targets, int unlinked)
    {
        IsRead = isRead;
        _targets = targets;
        Unlinked = unlinked;
    }

    /// <summary>The chat's <c>chat.md</c> mirrors its text, so the chat tells which message each reply answers.</summary>
    public bool IsRead { get; }

    /// <summary>A Web chat with a <c>chat.md</c> that does not mirror its text.</summary>
    public bool IsUnmatched { get; private init; }

    /// <summary>Replies whose quote matches no earlier message of its author.</summary>
    public int Unlinked { get; }

    /// <summary>The entry the reply at <paramref name="entryIndex"/> answers.</summary>
    public int? TargetOf(int entryIndex) => _targets.TryGetValue(entryIndex, out var target) ? target : null;

    public static WhatsAppReplies Of(WhatsAppChat chat)
    {
        if (chat is not { Source: WhatsAppSource.Web, Markdown: { } markdown })
            return new WhatsAppReplies(isRead: false, [], unlinked: 0);

        if (!Mirrors(markdown.Entries, chat.Entries))
            return new WhatsAppReplies(isRead: false, [], unlinked: 0) { IsUnmatched = true };

        var targets = new Dictionary<int, int>();
        var unlinked = 0;
        var index = new MessageIndex(chat.Entries);
        for (var at = 0; at < chat.Entries.Count; at++)
        {
            if (markdown.Entries[at].Quote is not { } quote || chat.Entries[at].Kind != WhatsAppEntryKind.Message)
                continue;

            if (index.TargetOf(quote, at) is { } found)
                targets[at] = found;
            else
                unlinked++;
        }

        return new WhatsAppReplies(isRead: true, targets, unlinked);
    }

    private static bool Mirrors(IReadOnlyList<MarkdownEntry> lines, IReadOnlyList<WhatsAppEntry> entries)
    {
        if (lines.Count != entries.Count)
            return false;

        for (var at = 0; at < lines.Count; at++)
        {
            var (line, entry) = (lines[at], entries[at]);
            var isSameHour = line.HasHalfDay ? line.Hour % 12 == entry.Time.Hour % 12 : line.Hour == entry.Time.Hour;
            var isSameAuthor = (line.Author, entry.Author) switch
            {
                (null, null) => true,
                ({ } shown, { } written) => WhatsAppNames.Shown(shown) == WhatsAppNames.Shown(written),
                _ => false,
            };
            if (!isSameHour || line.Minute != entry.Time.Minute || !isSameAuthor)
                return false;
        }

        return true;
    }

    /// <summary>The messages a quote may name, by author: by whole text at once, else looked through backwards.</summary>
    private sealed class MessageIndex(IReadOnlyList<WhatsAppEntry> entries)
    {
        private Dictionary<(string Author, string Text), List<int>>? _byText;

        public int? TargetOf(MarkdownQuote quote, int replyAt)
        {
            var author = WhatsAppNames.Shown(quote.Author);
            if (!quote.IsCut && ByText.TryGetValue((author, quote.Text), out var same) && NearestBefore(same, replyAt) is var nearest and >= 0)
                return same[nearest];

            var isStart = quote.IsCut || quote.Text.EndsWith(Ellipsis);
            var start = quote.IsCut ? quote.Text + '\n' : quote.Text.TrimEnd(Ellipsis);
            if (isStart && start.Length > 0
                && Backwards(replyAt, author, entry => entry.Text?.StartsWith(start, StringComparison.Ordinal) == true) is { } started)
            {
                return started;
            }

            if (WhatsAppLanguages.QuotedMediaOf(quote.Text) is not { } media)
                return null;

            return Backwards(replyAt, author, entry => media.Kinds.Contains(entry.Media) && IsCaptioned(entry, media.Caption, isStart));
        }

        private static bool IsCaptioned(WhatsAppEntry entry, string? caption, bool isStart) =>
            caption is null
            || (isStart ? entry.Text?.StartsWith(caption.TrimEnd(Ellipsis), StringComparison.Ordinal) == true : entry.Text == caption);

        private Dictionary<(string Author, string Text), List<int>> ByText => _byText ??= Build();

        private Dictionary<(string Author, string Text), List<int>> Build()
        {
            var byText = new Dictionary<(string Author, string Text), List<int>>();
            for (var at = 0; at < entries.Count; at++)
            {
                if (entries[at] is { Kind: WhatsAppEntryKind.Message, Author: { } author, Text: { } text })
                {
                    var key = (WhatsAppNames.Shown(author), text);
                    if (!byText.TryGetValue(key, out var list))
                        byText[key] = list = [];

                    list.Add(at);
                }
            }

            return byText;
        }

        private int? Backwards(int replyAt, string author, Func<WhatsAppEntry, bool> matches)
        {
            for (var at = replyAt - 1; at >= Math.Max(0, replyAt - MaxLookBack); at--)
            {
                if (entries[at] is { Kind: WhatsAppEntryKind.Message, Author: { } written } entry
                    && WhatsAppNames.Shown(written) == author && matches(entry))
                {
                    return at;
                }
            }

            return null;
        }

        // The index of the last position before the reply, or -1.
        private static int NearestBefore(List<int> positions, int replyAt)
        {
            var at = positions.BinarySearch(replyAt);
            return (at >= 0 ? at : ~at) - 1;
        }
    }
}
