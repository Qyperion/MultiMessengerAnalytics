using MultiMessengerAnalytics.Domain.Models;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Hashtag entities win when the source marks every hashtag as one; a message without entities, or from a
/// source that does not, falls back to a "#tag" scan of the text that skips a "#" within a link, so a URL fragment is
/// no hashtag, while a tag glued to a domain or a product name ("#summer.it", "#ASP.NET") keeps its word. A
/// digits-only tag is rejected, matching Telegram's "at least one letter" rule.</summary>
internal static partial class HashtagParser
{
    // "#" must not be glued to a preceding word character, so "a#b" is no hashtag.
    [GeneratedRegex(@"(?<![\w#])#(?<tag>\w{1,100})")]
    private static partial Regex HashtagRegex();

    public static IEnumerable<string> Parse(MessageFacts fact)
    {
        var message = fact.Message;
        if (fact.EntitiesAreComplete && message.Entities is { Count: > 0 })
        {
            foreach (var entity in message.Entities)
            {
                if (entity.Type != TextEntityType.Hashtag)
                    continue;

                if (Normalize(entity.SliceOf(message.Text)) is { } tag)
                    yield return tag;
            }
            yield break;
        }

        if (message.Text is not { } text)
            yield break;

        var links = fact.TextLinks;
        foreach (Match match in HashtagRegex().Matches(text))
            if (!links.IsWithinALink(match.Index) && Normalize(match.Groups["tag"].Value) is { } tag)
                yield return tag;
    }

    private static string? Normalize(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return null;

        var tag = raw.TrimStart('#');
        if (tag.Length == 0 || !tag.Any(char.IsLetter))
            return null;

        return tag.ToLowerInvariant();
    }
}
