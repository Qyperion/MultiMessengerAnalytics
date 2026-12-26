using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>The "@" must not follow a word character, so an email is not a mention. Callers compare against
/// <see cref="Domain.Models.User.Username"/> case-insensitively.</summary>
internal static partial class MentionParser
{
    [GeneratedRegex("(?<![A-Za-z0-9_@])@(?<handle>[A-Za-z][A-Za-z0-9_]{4,31})")]
    private static partial Regex MentionRegex();

    public static IEnumerable<string> Parse(string? text)
    {
        if (string.IsNullOrEmpty(text))
            yield break;

        foreach (Match match in MentionRegex().Matches(text))
            yield return match.Groups["handle"].Value;
    }
}
