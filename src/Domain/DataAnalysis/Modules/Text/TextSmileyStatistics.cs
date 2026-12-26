using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public sealed record SmileyCount(string Smiley, int Count);

/// <summary>Smileys typed as text — <c>:)</c>, <c>xD</c>, a bracket run <c>)))</c> — apart from emoji, in text messages
/// without their links.</summary>
public sealed partial class TextSmileyStatistics
{
    private const int TopCount = 10;
    private const string SmileyFollowers = ".,!?…";

    // "а ты?)" ends in a smiley; after a digit a bracket is as often a list number — "1) 2)", "10(?)".
    private const string BracketSmileyLeaders = "?!";

    public int TextMessagesCount { get; }
    public int MessagesWithSmileyCount { get; }

    /// <summary>0..1; null below <see cref="StatisticsConstants.TextHabits.MinTextMessagesForShare"/> text messages.</summary>
    public double? MessagesWithSmileyShare { get; }

    /// <summary>Normalized: <c>:-)</c> counts as <c>:)</c>, <c>)))</c> as <c>)</c>.</summary>
    public IReadOnlyList<SmileyCount> TopSmileys { get; }

    /// <summary>Calendar years with a text message, ascending.</summary>
    public IReadOnlyList<YearShare> ByYear { get; }

    public TextSmileyStatistics(MessagesCache cache)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var years = new YearlyShareTally(StatisticsConstants.TextHabits.MinTextMessagesForShare);

        foreach (var fact in cache.TextFacts)
        {
            var smileys = Find(fact.TextLinks.TextWithoutLinks);
            foreach (var smiley in smileys)
                counts.Increment(smiley);

            years.Add(fact.Message.Date, smileys.Count > 0);

            if (smileys.Count > 0)
                MessagesWithSmileyCount++;
        }

        TextMessagesCount = cache.TextFacts.Count;
        TopSmileys = WordRanking.Rank(counts).Take(TopCount).Select(entry => new SmileyCount(entry.Key, entry.Value)).ToList();
        MessagesWithSmileyShare = years.ShareOf(MessagesWithSmileyCount, TextMessagesCount);
        ByYear = years.Years();
    }

    public double? ShareIn(int year) => ByYear.FirstOrDefault(entry => entry.Year == year)?.Share;

    internal static IReadOnlyList<string> Find(string text)
    {
        List<string> found = [];
        var masked = text.ToCharArray();

        foreach (Match match in WesternSmiley().Matches(text))
        {
            found.Add(NormalizeWestern(match.Value));
            Array.Fill(masked, ' ', match.Index, match.Length);
        }

        FindBracketRuns(masked, found);
        return found;
    }

    // A run of ")" that would close a bracket opened earlier in the message closes it instead; only the rest of the run
    // is a smiley.
    private static void FindBracketRuns(char[] text, List<string> found)
    {
        int open = 0;
        int index = 0;
        while (index < text.Length)
        {
            char bracket = text[index];
            if (bracket is not ('(' or ')'))
            {
                index++;
                continue;
            }

            int end = index;
            while (end < text.Length && text[end] == bracket)
                end++;

            int length = end - index;
            bool standsAlone = IsBracketSmileyStart(text, index) && IsSmileyEnd(text, end);

            if (bracket == '(')
            {
                if (standsAlone)
                    found.Add("(");
                else
                    open += length;
            }
            else
            {
                int closed = Math.Min(open, length);
                open -= closed;
                if (standsAlone && length > closed)
                    found.Add(")");
            }

            index = end;
        }
    }

    private static bool IsBracketSmileyStart(char[] text, int index) =>
        index == 0
        || char.IsWhiteSpace(text[index - 1])
        || char.IsLetter(text[index - 1])
        || BracketSmileyLeaders.Contains(text[index - 1]);

    private static bool IsSmileyEnd(char[] text, int end) =>
        end == text.Length || char.IsWhiteSpace(text[end]) || SmileyFollowers.Contains(text[end]);

    private static string NormalizeWestern(string smiley)
    {
        if (smiley.Length > 2 && smiley[0] is ':' or ';' && smiley[1] == '-')
            smiley = smiley.Remove(1, 1);

        int keep = smiley.Length;
        while (keep > 2 && smiley[keep - 1] == smiley[keep - 2] && smiley[keep - 1] is ')' or '(' or 'D')
            keep--;
        smiley = smiley[..keep];

        return smiley == ":p" ? ":P" : smiley;
    }

    [GeneratedRegex(@"(?<=^|\s)(?::-?\)+|:-?\(+|;-?\)+|:-?D+|[xX]D+|:-?[Pp]|:/|:\||:\*|:'\(|:3|:O|<3|\^_\^|\^\^|-_-|o_O|O_o|T_T|=\)+|=\(+)(?=$|\s|[.,!?…])", RegexOptions.CultureInvariant)]
    private static partial Regex WesternSmiley();
}
