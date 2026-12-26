using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

/// <summary>The symbols of a text are its graphemes that are no letter, digit, space or invisible mark and hold no
/// emoji: an emoji is counted among the emoji, a combining mark belongs to the letter it sits on.</summary>
internal static class TextSymbols
{
    /// <summary>In the order each symbol was first seen.</summary>
    public static Dictionary<string, int> Count(IReadOnlyList<MessageFacts> textFacts)
    {
        var clusterCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var clusterLookup = clusterCounts.GetAlternateLookup<ReadOnlySpan<char>>();
        foreach (var fact in textFacts)
        {
            ReadOnlySpan<char> text = fact.TextLinks.TextWithoutLinks.Normalize(NormalizationForm.FormC);
            while (!text.IsEmpty)
            {
                int length = StandsAlone(text) ? 1 : StringInfo.GetNextTextElementLength(text);
                var cluster = text[..length];
                if (length > 1 || !(char.IsLetterOrDigit(cluster[0]) || char.IsWhiteSpace(cluster[0])))
                    CollectionsMarshal.GetValueRefOrAddDefault(clusterLookup, cluster, out _)++;
                text = text[length..];
            }
        }

        var symbolCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (cluster, count) in clusterCounts)
        {
            if (SymbolOf(cluster) is { } symbol)
                CollectionsMarshal.GetValueRefOrAddDefault(symbolCounts, symbol, out _) += count;
        }

        return symbolCounts;
    }

    // Spares the grapheme search for a lone character: only what follows it can join it into one grapheme.
    private static bool StandsAlone(ReadOnlySpan<char> text) =>
        !char.IsSurrogate(text[0])
        && (text.Length == 1 || CharUnicodeInfo.GetUnicodeCategory(text[1]) is not (
            UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark
            or UnicodeCategory.Format or UnicodeCategory.Surrogate));

    // A variation selector only picks how the same symbol is drawn.
    private static string? SymbolOf(string cluster)
    {
        var first = Rune.GetRuneAt(cluster, 0);
        if (Rune.IsLetterOrDigit(first) || Rune.IsWhiteSpace(first) || IsMarkOrInvisible(Rune.GetUnicodeCategory(first))
            || cluster.ContainsEmoji())
            return null;

        return cluster.WithoutVariationSelectors();
    }

    private static bool IsMarkOrInvisible(UnicodeCategory category) => category is UnicodeCategory.NonSpacingMark
        or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Control
        or UnicodeCategory.Format or UnicodeCategory.Surrogate or UnicodeCategory.PrivateUse
        or UnicodeCategory.OtherNotAssigned;
}
