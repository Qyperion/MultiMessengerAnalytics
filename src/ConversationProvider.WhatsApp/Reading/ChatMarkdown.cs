using MultiMessengerAnalytics.ConversationProvider.FileImport.Text;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

/// <summary>The message a line of Web's <c>chat.md</c> quotes, as it writes it: by its author's name and its text.</summary>
/// <param name="Text">Without the marks of direction, as the text of an entry.</param>
/// <param name="IsCut">The quote's line does not close: the text goes on in the lines after it, which are not kept.</param>
internal sealed record MarkdownQuote(string Author, string Text, bool IsCut);

/// <summary>A line of <c>chat.md</c>: what it tells of the line of <c>chat.txt</c> it mirrors, and what it quotes.</summary>
/// <param name="HasHalfDay">The time is of a twelve-hour clock: the browser's locale writes it, not WhatsApp.</param>
/// <param name="Author">Null for a line of WhatsApp's own.</param>
internal sealed record MarkdownEntry(int Hour, int Minute, bool HasHalfDay, string? Author, MarkdownQuote? Quote);

/// <summary>
/// Web's <c>chat.md</c>: the same lines as <c>chat.txt</c> in the same order, under headings of days, with the time
/// to the minute in the browser's locale — and, alone of every source, the message a reply quotes. Only what a line's
/// start tells is kept, never its text: the quote is what <c>chat.txt</c> lacks.
/// </summary>
internal sealed partial class ChatMarkdown
{
    private const string QuoteStart = "> _";
    private const char QuoteEnd = '_';
    private const string QuoteAuthorEnd = ": ";

    /// <summary>The first line, which names the chat.</summary>
    public string? Title { get; private init; }

    public required IReadOnlyList<MarkdownEntry> Entries { get; init; }

    public static async Task<ChatMarkdown> ReadAsync(TextLineReader lines, CancellationToken cancellationToken)
    {
        string? title = null;
        List<MarkdownEntry> entries = [];
        var authors = new Dictionary<string, string>(StringComparer.Ordinal);
        MarkdownEntry? awaitingQuote = null;
        while (await lines.ReadAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            title ??= line.Text;
            if (awaitingQuote is not null)
            {
                if (QuoteOf(line.Text) is { } quote)
                    entries[^1] = awaitingQuote with { Quote = quote with { Author = Shared(authors, quote.Author) } };

                awaitingQuote = null;
            }

            if (EntryStart().Match(line.Text) is not { Success: true } start)
                continue;

            var isService = start.Groups["service"].Success;
            var entry = new MarkdownEntry(
                DateLines.NumberOf(start.Groups["hour"].ValueSpan),
                DateLines.NumberOf(start.Groups["minute"].ValueSpan),
                HasHalfDay: (start.Groups["before"].Value + start.Groups["after"].Value).Any(char.IsLetter),
                Author: isService ? null : Shared(authors, start.Groups["author"].Value),
                Quote: null);
            entries.Add(entry);

            // A reply's text starts on the line after its quote, so the line of its author holds nothing more.
            if (!isService && start.Groups["text"].Length == 0)
                awaitingQuote = entry;
        }

        return new ChatMarkdown { Title = title, Entries = entries };
    }

    private static MarkdownQuote? QuoteOf(string line)
    {
        if (!line.StartsWith(QuoteStart, StringComparison.Ordinal))
            return null;

        var body = line[QuoteStart.Length..];
        var isClosed = body.Length > 0 && body[^1] == QuoteEnd;
        if (isClosed)
            body = body[..^1];

        var authorEnd = body.IndexOf(QuoteAuthorEnd, StringComparison.Ordinal);
        return authorEnd <= 0
            ? null
            : new MarkdownQuote(body[..authorEnd], DateLines.WithoutDirectionMarks(body[(authorEnd + QuoteAuthorEnd.Length)..]), IsCut: !isClosed);
    }

    // A chat of a hundred thousand lines names a few people: each name is kept once.
    private static string Shared(Dictionary<string, string> authors, string author)
    {
        if (authors.TryGetValue(author, out var known))
            return known;

        authors[author] = author;
        return author;
    }

    // The half of the day stands on either side of the time: "[8:21 PM]", "[오후 8:21]".
    [GeneratedRegex(@"^\[(?<before>[^\]\d]{1,12})?(?<hour>\d{1,2})[:.](?<minute>\d{2})(?<after>[^\]\d][^\]]{0,11})?\] (?:\*\*(?<author>.+?):\*\*(?: (?<text>.*))?|__(?<service>.*))$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex EntryStart();
}
