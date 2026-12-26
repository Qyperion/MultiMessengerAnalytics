using MultiMessengerAnalytics.ConversationProvider.Models.Base;

using System.Buffers;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>
/// How a text is formatted, by the marks a phone's export leaves around the words: <c>*bold*</c>, <c>_italic_</c>,
/// <c>~struck~</c>, <c>`code`</c>, a block between three backticks, a line after <c>&gt; </c>. A mark counts by the rules
/// WhatsApp shows it by, else snake_case and 2*3*4 would read as formatted; the marks stay in the text.
/// </summary>
internal static partial class WhatsAppFormatting
{
    private const string Fence = "```";
    private const string QuoteStart = "> ";

    private static readonly SearchValues<char> Marks = SearchValues.Create("*_~`>");

    public static List<DtoTextEntity> Of(string? text)
    {
        if (text is null || !text.AsSpan().ContainsAny(Marks))
            return [];

        var blocks = BlocksOf(text);
        List<Stretch> links = [.. Link().Matches(text).Select(link => new Stretch(link.Index, link.Index + link.Length, MarkLength: 0))];
        var inline = MarkedWith('`', text, blocks, links);
        List<Stretch> code = [.. blocks, .. inline];
        IEnumerable<DtoTextEntity> entities =
        [
            .. EntitiesOf(DtoTextEntityType.Pre, blocks),
            .. EntitiesOf(DtoTextEntityType.Code, inline),
            .. EntitiesOf(DtoTextEntityType.Bold, MarkedWith('*', text, code, links)),
            .. EntitiesOf(DtoTextEntityType.Italic, MarkedWith('_', text, code, links)),
            .. EntitiesOf(DtoTextEntityType.Strikethrough, MarkedWith('~', text, code, links)),
            .. EntitiesOf(DtoTextEntityType.Blockquote, QuotesOf(text, blocks)),
        ];
        return [.. entities.OrderBy(entity => entity.Offset)];
    }

    /// <summary>A formatted part of the text with its marks, each <paramref name="MarkLength"/> long.</summary>
    /// <param name="End">After its last character.</param>
    private readonly record struct Stretch(int Start, int End, int MarkLength)
    {
        public bool Holds(int at) => at >= Start && at < End;
    }

    private static IEnumerable<DtoTextEntity> EntitiesOf(DtoTextEntityType type, IEnumerable<Stretch> stretches) =>
        stretches.Select(stretch => new DtoTextEntity
        {
            Type = type,
            Offset = stretch.Start + stretch.MarkLength,
            Length = stretch.End - stretch.Start - (2 * stretch.MarkLength),
        });

    private static List<Stretch> BlocksOf(string text)
    {
        var blocks = new List<Stretch>();
        for (var at = 0; text.IndexOf(Fence, at, StringComparison.Ordinal) is var start and >= 0;)
        {
            var close = text.IndexOf(Fence, start + Fence.Length, StringComparison.Ordinal);
            if (close < 0)
                break;

            at = close + Fence.Length;
            if (!text.AsSpan(start + Fence.Length, close - start - Fence.Length).IsWhiteSpace())
                blocks.Add(new Stretch(start, at, Fence.Length));
        }

        return blocks;
    }

    private static IEnumerable<Stretch> QuotesOf(string text, List<Stretch> blocks)
    {
        for (var at = 0; at < text.Length;)
        {
            var end = text.IndexOf('\n', at) is var next and >= 0 ? next : text.Length;
            var line = text.AsSpan(at, end - at);
            if (line.Length > QuoteStart.Length && line.StartsWith(QuoteStart) && line[QuoteStart.Length] != ' ' && !IsWithin(blocks, at))
                yield return new Stretch(at + QuoteStart.Length, end, MarkLength: 0);

            at = end + 1;
        }
    }

    /// <summary>The words from a mark to the nearest one that may close it on the same line.</summary>
    private static List<Stretch> MarkedWith(char mark, string text, List<Stretch> code, List<Stretch> links)
    {
        var marked = new List<Stretch>();
        int? opened = null;
        for (var at = 0; at < text.Length; at++)
        {
            if (text[at] == '\n')
                opened = null;

            if (text[at] != mark || IsWithin(code, at) || IsKeycap(text, at))
                continue;

            if (opened is { } start)
            {
                if (Closes(text, at) && !text.AsSpan(start + 1, at - start - 1).Trim(mark).IsEmpty)
                {
                    marked.Add(new Stretch(start, at + 1, MarkLength: 1));
                    opened = null;
                }
            }
            else if (Opens(text, at) && !IsWithin(links, at))
            {
                opened = at;
            }
        }

        return marked;
    }

    private static bool Opens(string text, int at) =>
        (at == 0 || IsEdge(text[at - 1])) && at + 1 < text.Length && !char.IsWhiteSpace(text[at + 1]);

    private static bool Closes(string text, int at) =>
        !char.IsWhiteSpace(text[at - 1]) && (at + 1 == text.Length || IsEdge(text[at + 1]));

    // Half of a surrogate pair is an emoji's, like the variation selector.
    private static bool IsEdge(char character) =>
        char.IsWhiteSpace(character) || char.IsPunctuation(character) || char.IsSymbol(character) || char.IsSurrogate(character)
        || character == '\uFE0F';

    // The emoji of the asterisk's key starts with the asterisk itself.
    private static bool IsKeycap(string text, int at) =>
        text.AsSpan(at + 1).StartsWith("\u20E3") || text.AsSpan(at + 1).StartsWith("\uFE0F\u20E3");

    private static bool IsWithin(List<Stretch> stretches, int at) => stretches.Exists(stretch => stretch.Holds(at));

    [GeneratedRegex(@"https?://\S+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Link();
}
