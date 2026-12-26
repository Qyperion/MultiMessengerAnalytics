using MultiMessengerAnalytics.Domain.DataAnalysis;

using System.Net;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TabMatrix;

/// <summary>A tab's markup as its render left it, with what may never be in it.</summary>
internal sealed partial record RenderedTab(string Markup)
{
    /// <summary>The kinds whose blocks a card's title names plainly enough to be found without the browser.</summary>
    private static readonly IReadOnlyDictionary<SourceData, Regex> BlockTitles = new Dictionary<SourceData, Regex>
    {
        [SourceData.Reactions] = TitleWord("reaction"),
        [SourceData.Edits] = TitleWord("edit"),
        [SourceData.Forwards] = TitleWord("forward"),
        [SourceData.Calls] = TitleWord("call"),
        [SourceData.Polls] = TitleWord("poll"),
        [SourceData.StickerPacks] = TitleWord("sticker pack"),
        [SourceData.InlineBots] = TitleWord("inline bot"),
        [SourceData.Formatting] = TitleWord("formatting"),
    };

    public string Text { get; } = WebUtility.HtmlDecode(Tag().Replace(Markup, " "));

    public IEnumerable<string> Problems(Func<SourceData, bool> tells)
    {
        if (string.IsNullOrWhiteSpace(Text))
            yield return "renders no text";

        foreach (var bad in BadText().Matches(Text).Select(match => match.Value).Distinct())
            yield return $"shows “{bad}”: {Around(Text, bad)}";

        foreach (var bad in BadAttribute().Matches(Markup).Select(match => match.Value).Distinct())
            yield return $"writes “{bad}” into the markup";

        var notes = MissingDataNote().Count(Markup);
        if (notes > 1)
            yield return $"shows {notes} notes on missing data";

        var titles = CardTitles().Matches(Markup).Select(match => WebUtility.HtmlDecode(Tag().Replace(match.Groups["title"].Value, " ")).Trim()).ToList();
        foreach (var (kind, title) in BlockTitles)
            if (!tells(kind) && titles.FirstOrDefault(title.IsMatch) is { } shown)
                yield return $"shows the block “{shown}” though the source tells no {kind}";
    }

    private static string Around(string text, string part)
    {
        var at = text.IndexOf(part, StringComparison.Ordinal);
        var start = Math.Max(0, at - 60);
        return Spaces().Replace(text.Substring(start, Math.Min(text.Length - start, part.Length + 120)), " ").Trim();
    }

    private static Regex TitleWord(string word) => new($@"\b{word}", RegexOptions.IgnoreCase);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();

    // “∞×”, a ratio to nothing, is written on purpose.
    [GeneratedRegex(@"\b(?:NaN|undefined|Infinity|null)\b|∞(?!×)|\{\d+\}|\bSystem\.[A-Z]\w*|\bMultiMessengerAnalytics\.\w+|\w+`\d")]
    private static partial Regex BadText();

    [GeneratedRegex(@"=""[^""]*\b(?:NaN|Infinity)\b[^""]*""")]
    private static partial Regex BadAttribute();

    [GeneratedRegex(@"class=""[^""]*\bmissing-data-note\b")]
    private static partial Regex MissingDataNote();

    [GeneratedRegex(@"<div class=""ant-card-head-title"">(?<title>.*?)</div>|<h2 class=""[^""]*\bstat-section-title\b[^""]*"">(?<title>.*?)</h2>", RegexOptions.Singleline)]
    private static partial Regex CardTitles();
}
