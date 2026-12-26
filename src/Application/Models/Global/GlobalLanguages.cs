using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>Per-chat language fractions do not merge, so each chat weighs in with its side's text messages, as a member does
/// in <see cref="MemberLanguages"/>. Shares are of the text whose language was detected, the languages a summary leaves out
/// included, wherever a side's languages are shown, so the same language reads the same share on every tab.</summary>
public static class GlobalLanguages
{
    private const double Percent = 100;

    // Shares that cover all the detected text still leave a rounding crumb.
    private const double NothingLeft = 1e-9;

    /// <returns>The languages <see cref="ListedLanguage"/> names, the largest first.</returns>
    public static IReadOnlyList<LanguageSplitSlice> Listed(IEnumerable<ChatSummarySide> sides)
    {
        ArgumentNullException.ThrowIfNull(sides);

        var detected = sides.Where(side => side.Languages.Count > 0).ToList();
        int textMessages = detected.Sum(side => side.TextMessagesCount);
        return
        [
            .. MemberLanguages.WeightedByText(detected.Select(side => (side.Languages, side.TextMessagesCount)))
                .Where(language => ListedLanguage.Is(language, textMessages))
                .Select(language => new LanguageSplitSlice(language.Language, Percent * language.Fraction)),
        ];
    }

    /// <returns>The first <paramref name="named"/> of <see cref="Listed"/>, then one
    /// <see cref="DetectedLanguageRows.OtherName"/> slice for the rest, so the slices add up to 100; empty without a listed
    /// language.</returns>
    public static IReadOnlyList<LanguageSplitSlice> Split(IEnumerable<ChatSummarySide> sides, int named)
    {
        var shown = Listed(sides).Take(named).ToList();
        if (shown.Count == 0)
            return [];

        double other = Percent - shown.Sum(slice => slice.Share);
        return other > NothingLeft ? [.. shown, new LanguageSplitSlice(DetectedLanguageRows.OtherName, other)] : shown;
    }
}
