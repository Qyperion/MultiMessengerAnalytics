using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>What the members of a chat wrote together, by language: each member's own shares weighed by their text
/// messages, as <see cref="GlobalLanguages"/> weighs chats. Detecting the pooled text anew reads other chunks, so it
/// names a language no member has and leaves out one every member has.</summary>
public static class MemberLanguages
{
    /// <returns>Shares of the text of those with a detected language, the largest first; they add up to 1 where each lists
    /// every language it has.</returns>
    public static IReadOnlyList<DetectedLang> WeightedByText(
        IEnumerable<(IReadOnlyList<DetectedLang> Languages, int TextMessages)> members)
    {
        ArgumentNullException.ThrowIfNull(members);

        var detected = members.Where(member => member.Languages.Count > 0 && member.TextMessages > 0).ToList();
        double textMessages = detected.Sum(member => member.TextMessages);
        return
        [
            .. detected
                .SelectMany(member => member.Languages.Select(language => (language.Language, TextMessages: language.Fraction * member.TextMessages)))
                .GroupBy(share => share.Language, StringComparer.Ordinal)
                .Select(language => new DetectedLang(language.Key, language.Sum(share => share.TextMessages) / textMessages))
                .Where(language => language.Fraction > 0)
                .OrderByDescending(language => language.Fraction)
                .ThenBy(language => language.Language, StringComparer.Ordinal),
        ];
    }
}
