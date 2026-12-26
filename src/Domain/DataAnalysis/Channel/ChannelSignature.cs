using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

/// <summary>Lines a channel repeats across its posts (a footer, its handle). Word and emoji rankings leave them out, or
/// the footer tops them; hashtags and post length still count them. The links leave out only those a line repeats with it:
/// a "Source" closing every post hides another address each time.</summary>
public sealed partial class ChannelSignature
{
    public static ChannelSignature None { get; } = new([], []);

    public IReadOnlyList<SignatureLine> Lines { get; }

    public int TextPostsCount { get; }

    public bool IsEmpty => Lines.Count == 0;

    private readonly HashSet<string> _lineTexts;
    private readonly HashSet<LineLink> _repeatedLinks;

    private ChannelSignature(IReadOnlyList<SignatureLine> lines, IReadOnlyList<MessageFacts> textFacts)
    {
        Lines = lines;
        TextPostsCount = textFacts.Count;
        _lineTexts = lines.Select(line => line.Text).ToHashSet(StringComparer.Ordinal);
        _repeatedLinks = FindRepeatedLinks(textFacts);
    }

    internal static ChannelSignature Find(IReadOnlyList<MessageFacts> textFacts)
    {
        if (textFacts.Count < StatisticsConstants.Channel.SignatureMinTextPosts)
            return None;

        var postsByLine = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var fact in textFacts)
        {
            foreach (var line in SplitLines(TextOf(fact)).Select(Normalize).Where(line => line.Length > 0).Distinct())
                postsByLine.Increment(line);
        }

        int minPosts = ShareOf(textFacts.Count, StatisticsConstants.Channel.SignatureMinPostsPercent);
        var lines = postsByLine
            .Where(entry => entry.Value >= minPosts)
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => new SignatureLine(entry.Key, entry.Value))
            .ToList();

        return lines.Count == 0 ? None : new ChannelSignature(lines, textFacts);
    }

    private static int ShareOf(int posts, int percent) => (int)Math.Ceiling(posts * percent / 100.0);

    private HashSet<LineLink> FindRepeatedLinks(IReadOnlyList<MessageFacts> textFacts)
    {
        var postsByLink = new Dictionary<LineLink, int>();
        foreach (var fact in textFacts)
        {
            foreach (var link in PlacedLinksOf(fact).Select(placed => LinkOfALine(fact, placed)).OfType<LineLink>().Distinct())
                postsByLink.Increment(link);
        }

        var minPostsByLine = Lines.ToDictionary(line => line.Text, line => MinPostsWithLink(line.PostsCount), StringComparer.Ordinal);
        return postsByLink
            .Where(entry => entry.Value >= minPostsByLine[entry.Key.Line])
            .Select(entry => entry.Key)
            .ToHashSet();
    }

    private static int MinPostsWithLink(int postsWithLine) => Math.Max(
        ShareOf(postsWithLine, StatisticsConstants.Channel.SignatureLinkMinPostsPercent),
        StatisticsConstants.Channel.SignatureLinkMinPosts);

    internal IReadOnlyList<MessageFacts> LeaveOut(IReadOnlyList<MessageFacts> textFacts) =>
        IsEmpty ? textFacts : textFacts.Select(WithoutSignature).ToList();

    internal IReadOnlyList<LinkInfo> LinksOutside(MessageFacts fact) => IsEmpty
        ? LinkParser.ResolveLinks(fact.Message, fact.TextLinks, fact.EntitiesAreComplete)
        : [.. PlacedLinksOf(fact)
            .Where(placed => LinkOfALine(fact, placed) is not { } link || !_repeatedLinks.Contains(link))
            .Select(placed => placed.Link)];

    private static IEnumerable<LinkParser.PlacedLink> PlacedLinksOf(MessageFacts fact) =>
        LinkParser.ResolvePlacedLinks(fact.Message, fact.TextLinks, fact.EntitiesAreComplete);

    /// <summary>A link stands on the line it starts on.</summary>
    /// <returns>Null for a link outside the lines of the signature.</returns>
    private LineLink? LinkOfALine(MessageFacts fact, LinkParser.PlacedLink placed)
    {
        var text = TextOf(fact);
        if (placed.Start < 0 || placed.Start >= text.Length)
            return null;

        int start = text.AsSpan(0, placed.Start).LastIndexOf('\n') + 1;
        int length = text.AsSpan(placed.Start).IndexOf('\n');
        var line = Normalize(length < 0 ? text[start..] : text[start..(placed.Start + length)]);
        return _lineTexts.Contains(line) ? new LineLink(line, placed.Link.Url) : null;
    }

    private MessageFacts WithoutSignature(MessageFacts fact)
    {
        var lines = SplitLines(TextOf(fact));
        var kept = lines.Where(line => !_lineTexts.Contains(Normalize(line))).ToList();
        if (kept.Count == lines.Length)
            return fact;

        var text = string.Join('\n', kept);
        var textWithoutLinks = LinkParser.ParseLinks(text).TextWithoutLinks;
        string[] emojis = [.. text.GetEmojis()];
        return new MessageFacts
        {
            Message = fact.Message,
            IsText = fact.IsText,
            TextLength = fact.TextLength,
            Words = [.. textWithoutLinks.GetWords()],
            Emojis = emojis,
            EmojisWithoutLinks = string.Equals(textWithoutLinks, text, StringComparison.Ordinal)
                ? emojis
                : [.. textWithoutLinks.GetEmojis()],
            LinkParseResult = fact.LinkParseResult,
            ReactionsCount = fact.ReactionsCount,
            EntitiesAreComplete = fact.EntitiesAreComplete,
        };
    }

    private static string TextOf(MessageFacts fact) => fact.Message.Text ?? string.Empty;

    private static string[] SplitLines(string text) => text.Split('\n');

    private static string Normalize(string line) => Whitespace().Replace(line, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private readonly record struct LineLink(string Line, string Url);
}

/// <param name="Text">With its whitespace collapsed.</param>
public sealed record SignatureLine(string Text, int PostsCount);
