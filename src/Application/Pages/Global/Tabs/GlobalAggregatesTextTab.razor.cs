using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class GlobalAggregatesTextTabComponent : GlobalAggregatesTabBase
{
    protected override string ScopeIntro => IsGroup
        ? "Me = my messages across all groups · Other members = every other member merged · All = whole-group totals."
        : base.ScopeIntro;

    private const int TopWordsShown = 40;
    private const int TopEmojiShown = 30;
    private const int TopReactionsShown = 24;

    protected string SelectedTextScopeKey { get; set; } = GlobalAggregatesView.AllKey;
    protected GlobalScope SelectedTextScope => View.ScopeByKey(SelectedTextScopeKey).Scope;

    protected IReadOnlyList<AggregateTokenCount> TopWords =>
        GetOrCompute(string.Create(CultureInfo.InvariantCulture, $"topwords:{SelectedTextScopeKey}:{CloudSettings.MinWordLength}"),
            () => GlobalAggregatesView.TopWords(
                SelectedTextScope, Result.CommonWords, TopWordsShown, CloudSettings.MinWordLength, ShowCommonWords));

    protected IReadOnlyList<AggregateTokenCount> TopEmoji =>
        GetOrCompute($"topemoji:{SelectedTextScopeKey}", () => GlobalAggregatesView.TopEmoji(SelectedTextScope, TopEmojiShown));

    protected bool TellsReactions => Tells(SourceData.Reactions);

    protected string? ReactionsNote => MissingNote(SourceData.Reactions);

    protected IReadOnlyList<AggregateTokenCount> TopReactions =>
        GetOrCompute($"topreactions:{SelectedTextScopeKey}",
            () => GlobalAggregatesView.TopReactions(SelectedTextScope, TopReactionsShown));

    protected int MaxWordCount => TopWords.Count > 0 ? TopWords[0].Count : 0;

    protected static IEnumerable<(string Glyph, int Count)> Chips(IEnumerable<AggregateTokenCount> tokens) =>
        tokens.Select(token => (token.Token, token.Count));

    /// <summary>Its <see cref="WordCloudSettings.MinWordLength"/> serves the top words as well as the cloud.</summary>
    protected WordCloudSettings CloudSettings { get; } = new();

    protected ChartOptions? WordCloudOption { get; private set; }

    private GlobalAnalysisResult? _builtResult;
    private bool _builtShowCommonWords;

    // Only the cloud needs rebuilding: unlike a member on the Words tab, the selected scope column never vanishes.
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (ReferenceEquals(_builtResult, Result) && _builtShowCommonWords == ShowCommonWords)
            return;

        _builtResult = Result;
        _builtShowCommonWords = ShowCommonWords;
        GenerateWordsCloud();
    }

    protected void GenerateWordsCloud()
    {
        var words = GlobalAggregatesView.TopWords(
                SelectedTextScope, Result.CommonWords, CloudSettings.DisplayedWordsCount, CloudSettings.MinWordLength, ShowCommonWords)
            .Select(word => WordCloudChart.Word(word.Token, word.Count))
            .ToArray();

        WordCloudOption = WordCloudChart.Options(words, CloudSettings.Shape);
    }
}
