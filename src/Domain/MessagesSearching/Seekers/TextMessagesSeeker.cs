using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Globalization;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.Domain.MessagesSearching.Seekers;

public sealed class TextMessagesSeeker(TextMessagesSearchOptions searchOptions)
    : MessagesSeeker<TextMessagesSearchOptions>(searchOptions)
{
    // Mirrors IsWordCharacter; \b would also count combining marks and connector punctuation, so the two modes would
    // part ways on whole words.
    private const string WordCharacter = @"[\p{L}\p{N}_]";

    // The pattern is the user's own: nested quantifiers can backtrack for days; an ordinary one takes about 1 ms.
    private static readonly TimeSpan PatternMatchTimeout = TimeSpan.FromSeconds(1);

    public override IReadOnlyList<MessageWithHighlightings> FilterMessages(IReadOnlyCollection<Message> allMessages)
    {
        IEnumerable<Message> filteredMessages = Prefilter(allMessages)
            .Where(message => !string.IsNullOrWhiteSpace(message.Text));

        filteredMessages = ApplyRangeFilter(
            filteredMessages,
            SearchOptions.MinMessageLength,
            SearchOptions.MaxMessageLength,
            message => message.Text?.Length ?? 0);

        if (SearchOptions.ContainMediaTypes is { Count: > 0 } mediaTypes)
            filteredMessages = filteredMessages.Where(message => mediaTypes.Contains(message.Media.Type));

        if (SegmentFinder() is not { } findSegments)
            return filteredMessages.Select(Unhighlighted).ToList();

        List<MessageWithHighlightings> hits = [];
        foreach (Message message in filteredMessages)
        {
            if (message.Text is { } text && findSegments(text) is { } segments)
                hits.Add(new MessageWithHighlightings { Message = message, TextSegments = segments });
        }

        return hits;
    }

    /// <summary>Null without a search text; the segments it returns are null when nothing matches.</summary>
    private Func<string, List<TextSegment>?>? SegmentFinder()
    {
        if (string.IsNullOrWhiteSpace(SearchOptions.Text))
            return null;

        string searchText = SearchOptions.Text.Trim();
        bool ignoreCase = SearchOptions.IgnoreCase;
        bool wholeWords = SearchOptions.WholeWords;

        if (!SearchOptions.UseRegularExpressions)
        {
            string typedText = searchText.WithAsciiApostrophes();
            return text => FindSegments(text, typedText, ignoreCase, wholeWords);
        }

        RegexOptions regexOptions = RegexOptions.CultureInvariant | RegexOptions.Compiled;
        if (ignoreCase)
            regexOptions |= RegexOptions.IgnoreCase;

        string pattern = wholeWords ? WholeWordsPattern(searchText, regexOptions) : searchText;
        var regex = new Regex(pattern, regexOptions, PatternMatchTimeout);
        return text => FindSegments(text, regex);
    }

    // Keyboards type different apostrophes in one word ("п'ять"), so any of them finds the others.
    private static List<TextSegment>? FindSegments(string text, string searchText, bool ignoreCase, bool wholeWords)
    {
        var segments = new HighlightedSegments(text);
        string searchedText = text.WithAsciiApostrophes();
        CompareOptions compareOptions = ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None;
        int searchFrom = 0;

        while (true)
        {
            // A linguistic match skips weightless characters (a zero-width joiner, a soft hyphen), so its length need
            // not be the query's; a query of such characters alone matches an empty span.
            int found = CultureInfo.InvariantCulture.CompareInfo.IndexOf(
                searchedText.AsSpan(searchFrom), searchText, compareOptions, out int matchLength);
            if (found < 0 || matchLength == 0)
                break;

            int index = searchFrom + found;
            int end = index + matchLength;
            if (wholeWords && !StandsApart(text, index, end))
            {
                searchFrom = index + 1;
                continue;
            }

            segments.Highlight(index, end);
            searchFrom = end;
        }

        return segments.Finish();
    }

    private static string WholeWordsPattern(string searchText, RegexOptions options)
    {
        // A pattern that fails alone can parse once wrapped ("[" closes on the wrapper's bracket), so it is checked
        // alone first and fails the same way as without whole words.
        _ = new Regex(searchText, options & ~RegexOptions.Compiled, PatternMatchTimeout);
        return $"(?<!{WordCharacter})(?:{searchText})(?!{WordCharacter})";
    }

    private static bool StandsApart(string text, int start, int end) =>
        (start == 0 || !IsWordCharacter(text[start - 1])) && (end == text.Length || !IsWordCharacter(text[end]));

    private static bool IsWordCharacter(char character) =>
        char.IsLetter(character) || char.IsNumber(character) || character == '_';

    private static List<TextSegment>? FindSegments(string text, Regex regex)
    {
        var segments = new HighlightedSegments(text);

        // Matches are sought in the whole text so an anchor or a lookbehind sees what precedes them.
        foreach (ValueMatch match in regex.EnumerateMatches(text))
        {
            if (match.Length > 0)
                segments.Highlight(match.Index, match.Index + match.Length);
        }

        return segments.Finish();
    }

    /// <summary>Highlights come in text order and never overlap.</summary>
    private ref struct HighlightedSegments(string text)
    {
        private List<TextSegment>? _segments;
        private int _plainStart;

        public void Highlight(int start, int end)
        {
            _segments ??= [];
            if (start > _plainStart)
                _segments.Add(TextSegment.Plain(text[_plainStart..start]));

            _segments.Add(new TextSegment { Text = text[start..end], IsHighlighted = true });
            _plainStart = end;
        }

        /// <summary>Null when nothing was highlighted.</summary>
        public readonly List<TextSegment>? Finish()
        {
            if (_segments is not { } segments)
                return null;

            if (_plainStart < text.Length)
                segments.Add(TextSegment.Plain(text[_plainStart..]));

            return segments;
        }
    }
}
