using System.Text;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;

/// <summary>Turns the templates of the language lists — words with <c>{name}</c>, <c>{by}</c>, <c>{title}</c>,
/// <c>{kind}</c> and <c>{rest}</c> in place of what a line names — into expressions a whole line is matched
/// against.</summary>
internal static class WhatsAppTemplates
{
    private const string NameToken = "{name}";
    private const string ByToken = "{by}";
    private const string TitleToken = "{title}";
    private const string KindToken = "{kind}";
    private const string RestToken = "{rest}";

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

    /// <returns>One expression a line matches when it is any of the templates; null for no template.</returns>
    public static Regex? AnyOf(IEnumerable<string> templates)
    {
        var alternatives = templates.Distinct().Select(template => PatternOf(template, capture: false)).ToList();
        return alternatives.Count == 0
            ? null
            : new Regex($"^(?:{string.Join('|', alternatives)})$", RegexOptions.CultureInvariant, MatchTimeout);
    }

    /// <summary>The template's expression with the names it holds in the groups <c>name</c>, <c>by</c> and
    /// <c>title</c>.</summary>
    public static Regex Capturing(string template) =>
        new($"^{PatternOf(template, capture: true)}$", RegexOptions.CultureInvariant, MatchTimeout);

    /// <returns>An expression that finds any of the words, the longest first; null for no word.</returns>
    public static Regex? AlternativesOf(IEnumerable<string> words)
    {
        var alternatives = words.Distinct().OrderByDescending(word => word.Length).Select(Regex.Escape).ToList();
        return alternatives.Count == 0 ? null : new Regex(string.Join('|', alternatives), RegexOptions.CultureInvariant, MatchTimeout);
    }

    /// <summary>The length of the template's own words, without what it names.</summary>
    public static int LiteralLengthOf(string template) => new[] { NameToken, ByToken, TitleToken, KindToken, RestToken }
        .Aggregate(template, (literal, token) => literal.Replace(token, string.Empty, StringComparison.Ordinal)).Length;

    // A person's name holds no ": ", so a line someone wrote, "Name: text", never reads as a line of the service.
    private static string PatternOf(string template, bool capture)
    {
        var pattern = new StringBuilder();
        var at = 0;
        while (at < template.Length)
        {
            if (template.AsSpan(at).StartsWith(NameToken) || template.AsSpan(at).StartsWith(ByToken))
            {
                var token = template.AsSpan(at).StartsWith(NameToken) ? NameToken : ByToken;
                pattern.Append(capture ? $"(?<{token[1..^1]}>" : "(?:").Append("(?:(?!: )[^\\n])+?)");
                at += token.Length;
            }
            else if (template.AsSpan(at).StartsWith(TitleToken))
            {
                pattern.Append(capture ? "(?<title>[^\\n]*?)" : "[^\\n]*?");
                at += TitleToken.Length;
            }
            else if (template.AsSpan(at).StartsWith(KindToken))
            {
                pattern.Append("[A-Za-z0-9_]+");
                at += KindToken.Length;
            }
            else if (template.AsSpan(at).StartsWith(RestToken))
            {
                pattern.Append("[^\\n]*");
                at += RestToken.Length;
            }
            else
            {
                var next = template.IndexOf('{', at + 1);
                var literal = next < 0 ? template[at..] : template[at..next];
                pattern.Append(Regex.Escape(literal));
                at += literal.Length;
            }
        }

        return pattern.ToString();
    }
}
