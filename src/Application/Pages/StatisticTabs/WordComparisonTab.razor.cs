using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class WordComparisonTabComponent : StatisticsTabBase
{
    private const int TopComparisonCount = StatisticsDisplayConstants.Words.TopComparisonCount;
    private const int ComparedWordMinLength = StatisticsConstants.Words.DefaultMinWordLength;

    protected GroupBreakdown WordsBreakdown => BuildBreakdown(
        nameof(WordsBreakdown),
        rankMetric: user => user.CountStatistics.WordsCount,
        columns:
        [
            BreakdownColumn.Sum("Words", u => u.CountStatistics.WordsCount),
            BreakdownColumn.Sum("Characters", u => u.CountStatistics.CharsCount),
            BreakdownColumn.PerMemberCount("Distinct words", u => u.CountStatistics.VocabularyDiversity),
            BreakdownColumn.Sum("Emoji", u => u.WordsStatistics.TotalEmojiOccurrences),
        ]);

    protected bool HasUserComparison => !IsGroup && UsersStatistics.Count >= 2;

    protected IReadOnlyList<UserComparisonChartItem> WordComparisonChartItems =>
        GetOrCompute(nameof(WordComparisonChartItems), BuildWordComparison);

    protected IReadOnlyList<UserComparisonChartItem> EmojiComparisonChartItems =>
        GetOrCompute(nameof(EmojiComparisonChartItems), BuildEmojiComparison);

    protected MirroredBars? WordComparisonBars =>
        GetOrCompute(nameof(WordComparisonBars), () => MirroredOf(WordComparisonChartItems));

    protected MirroredBars? EmojiComparisonBars =>
        GetOrCompute(nameof(EmojiComparisonBars), () => MirroredOf(EmojiComparisonChartItems));

    protected IReadOnlyList<ExclusiveWordsRow> ExclusiveWordsRows =>
        GetOrCompute(nameof(ExclusiveWordsRows), BuildExclusiveWordsRows);

    protected bool HasComparisonBlocks =>
        WordComparisonChartItems.Count > 0 || EmojiComparisonChartItems.Count > 0 || ExclusiveWordsRows.Count > 0;

    private const int GroupSignatureItemsCount = 5;
    private const int GridColumns = 24;
    private const int GroupSignatureColumnsPerRow = 4;
    private const int MinGroupCatchphraseColumnsPerRow = 2;

    protected sealed record SignatureColumn(
        string MemberId, string Name, string Color,
        IReadOnlyList<SignatureWord> Words, IReadOnlyList<Catchphrase> Catchphrases);

    protected IReadOnlyList<SignatureColumn> SignatureColumns =>
        GetOrCompute(nameof(SignatureColumns), BuildSignatureColumns);

    protected bool HasSignatureWords => SignatureColumns.Any(column => column.Words.Count > 0);

    protected bool HasCatchphrases => IsGroup ? HasTextMessages : SignatureColumns.Any(column => column.Catchphrases.Count > 0);

    /// <summary>A group's members without a phrase are named under the blocks instead of holding an empty one each.</summary>
    protected IReadOnlyList<SignatureColumn> CatchphraseColumns => GetOrCompute(nameof(CatchphraseColumns), () =>
        IsGroup ? [.. SignatureColumns.Where(column => column.Catchphrases.Count > 0)] : SignatureColumns);

    protected IReadOnlyList<SignatureColumn> MembersWithoutCatchphrases => GetOrCompute(nameof(MembersWithoutCatchphrases), () =>
        IsGroup ? SignatureColumns.Where(column => column.Catchphrases.Count == 0).ToList() : []);

    protected int CatchphraseColumnSpan => IsGroup
        ? GridColumns / Math.Clamp(CatchphraseColumns.Count, MinGroupCatchphraseColumnsPerRow, GroupSignatureColumnsPerRow)
        : SignatureColumnSpan;

    protected int SignatureColumnSpan => IsGroup
        ? GridColumns / GroupSignatureColumnsPerRow
        : GridColumns / Math.Max(1, SignatureColumns.Count);

    protected static string SignatureWordsHint =>
        "Words this person uses markedly more often than the rest of the chat, weighed by how much each side wrote. " +
        $"Common words, names, mentioned usernames and words used fewer than {StatisticsConstants.SignatureWords.MinWordUses} times " +
        "are left out.";

    protected static string CatchphrasesHint =>
        $"Messages of at least {StatisticsConstants.SignatureWords.MinPhraseWords} words sent word for word " +
        $"{StatisticsConstants.SignatureWords.MinPhraseRepeats} times or more, ignoring case, spaces, stretched letters and " +
        "closing punctuation or bracket smileys; a bare link or e-mail and a message through a bot don't count.";

    // A group's "All" line flattens its members' lines in Count, so a group opens in Percent, and a pair of its members
    // as the group does. Each kind keeps its own choice for a tab that is shown another chat without a statistics page
    // around it.
    protected DistributionScaleMode LengthDistributionScale
    {
        get => CardView(IsGroup || IsPairOfGroupMembers ? DistributionScaleMode.Percent : DistributionScaleMode.Absolute, LengthDistributionScaleCard);
        set => KeepCardView(value, LengthDistributionScaleCard);
    }

    private string LengthDistributionScaleCard => $"{nameof(LengthDistributionScale)}:{Statistics.DialogKind}";

    protected ApexChartOptions<ChartPoint> LengthDistributionOptions =>
        LengthDistributionScale == DistributionScaleMode.Percent
            ? WordsDistributionByPercentOptions
            : WordsDistributionByCountOptions;

    protected IReadOnlyList<ChartSeries> LengthDistributionSeries =>
        GetOrCompute($"{nameof(LengthDistributionSeries)}:{LengthDistributionScale}", () => IsGroup
            ? SelectGroupSeries(LengthSeries(LengthDistributionScale), series => series.UserId).Select(item => item.Series).ToList()
            : LengthSeries(LengthDistributionScale));

    protected readonly ApexChartOptions<ChartPoint> WordsDistributionByCountOptions =
        CreateChartOptions<ChartPoint>(xAxisTitle: "Word length", yAxisTitle: "Words");

    protected readonly ApexChartOptions<ChartPoint> WordsDistributionByPercentOptions = WithShareTooltip(
        CreateChartOptions<ChartPoint>(xAxisTitle: "Word length", yAxisTitle: "Words %"));

    protected ApexChartOptions<UserComparisonChartItem> WordsComparisonChartOptions => GetOrCompute(nameof(WordsComparisonChartOptions), () =>
        UseWholeNumberValueAxis(
            CreateChartOptions<UserComparisonChartItem>(colors: SeriesColors, yAxisTitle: "Count", xAxisTitle: "Word", horizontalBar: false),
            WordComparisonChartItems.Select(item => (double)item.Count)));

    protected ApexChartOptions<UserComparisonChartItem> EmojisComparisonChartOptions => GetOrCompute(nameof(EmojisComparisonChartOptions), () =>
        UseWholeNumberValueAxis(
            UseEmojiCategoryLabels(CreateChartOptions<UserComparisonChartItem>(colors: SeriesColors, yAxisTitle: "Count", xAxisTitle: "Emoji", horizontalBar: false)),
            EmojiComparisonChartItems.Select(item => (double)item.Count)));

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        // Set here, not in the series getter: that must not mutate chart options on every render.
        List<string> colors = IsGroup
            ? SelectGroupSeries(LengthSeries(DistributionScaleMode.Absolute), series => series.UserId).Select(item => item.Color).ToList()
            : HasOneParticipant ? [.. SeriesColors] : [UserColorsPalette.Aggregate, .. SeriesColors];
        WordsDistributionByCountOptions.Colors = colors;
        WordsDistributionByPercentOptions.Colors = colors;
    }

    private IReadOnlyList<ChartSeries> LengthSeries(DistributionScaleMode scale)
    {
        var series = (scale == DistributionScaleMode.Percent
            ? Statistics.BaseChartStatistics.WordsLengthDistributionByPercentChart
            : Statistics.BaseChartStatistics.WordsLengthDistributionByCountChart) ?? [];
        return HasOneParticipant ? [.. series.Where(line => line.UserId is not null)] : series;
    }

    private List<UserComparisonChartItem> BuildWordComparison()
    {
        if (!HasUserComparison)
            return [];

        // Each list is cut to its most used words, so a word of one side is counted for the other, not looked up in its list.
        var words = UsersStatistics
            .SelectMany(ShownWords)
            .Select(word => word.Word)
            .Where(word => word.Length >= ComparedWordMinLength)
            .ToHashSet(StringComparer.Ordinal);
        return BuildTopComparison(UsersStatistics.ToDictionary(
            ResolveMemberName,
            user => words.ToDictionary(word => word, user.WordsStatistics.CountOf)));
    }

    private List<UserComparisonChartItem> BuildEmojiComparison()
    {
        if (!HasUserComparison)
            return [];

        var items = BuildTopComparison(UsersStatistics.ToDictionary(
            ResolveMemberName,
            u => u.WordsStatistics.EmojisCounts.ToDictionary(e => e.Emoji, e => e.Count)));
        int busiestEmojiUses = items.GroupBy(item => item.Category).Select(emoji => emoji.Sum(item => item.Count)).DefaultIfEmpty(0).Max();

        return busiestEmojiUses >= StatisticsDisplayConstants.Highlights.MinUsesForTopEmoji ? items : [];
    }

    /// <summary>Null unless exactly two people are compared: more of them keep the grouped columns.</summary>
    private static MirroredBars? MirroredOf(IReadOnlyList<UserComparisonChartItem> items)
    {
        var sides = items
            .GroupBy(item => item.UserName)
            .Select(person => new MirroredBarSide(
                person.Key, [.. person.Select(item => new MirroredBarPoint(item.Category, item.Count))]))
            .ToList();
        return sides is [var left, var right] ? new MirroredBars(left, right) : null;
    }

    private static List<UserComparisonChartItem> BuildTopComparison(Dictionary<string, Dictionary<string, int>> countsByUser)
    {
        var totals = countsByUser.Values
            .SelectMany(counts => counts)
            .GroupBy(entry => entry.Key)
            .Select(category => KeyValuePair.Create(category.Key, category.Sum(entry => entry.Value)));
        var allCategories = WordRanking.Rank(totals)
            .Take(TopComparisonCount)
            .Select(entry => entry.Key)
            .ToList();

        var result = new List<UserComparisonChartItem>();
        foreach (var category in allCategories)
        {
            foreach (var (userName, counts) in countsByUser)
            {
                counts.TryGetValue(category, out var count);
                result.Add(new UserComparisonChartItem
                {
                    Category = category,
                    UserName = userName,
                    Count = count,
                });
            }
        }

        return result;
    }

    private List<ExclusiveWordsRow> BuildExclusiveWordsRows()
    {
        if (!HasUserComparison)
            return [];

        var exclusivePerUser = UsersStatistics.ToDictionary(
            ResolveMemberName,
            user => ExclusiveWords
                .Of(user, UsersStatistics.Where(other => !ReferenceEquals(other, user)), ShowCommonWords, CommonWords)
                .Take(StatisticsDisplayConstants.Words.ExclusiveWordsTopCount)
                .ToList());

        var maxRows = exclusivePerUser.Values.Select(l => l.Count).DefaultIfEmpty(0).Max();
        var rows = new List<ExclusiveWordsRow>();
        for (int i = 0; i < maxRows; i++)
        {
            var row = new Dictionary<string, WordElement>();
            foreach (var (userName, list) in exclusivePerUser)
            {
                if (i < list.Count)
                    row[userName] = list[i];
            }
            rows.Add(new ExclusiveWordsRow(row));
        }

        return rows;
    }

    private List<SignatureColumn> BuildSignatureColumns()
    {
        var members = IsGroup ? TopMembersByMessages() : UsersStatistics;
        int shown = IsGroup ? GroupSignatureItemsCount : StatisticsConstants.SignatureWords.TopWordsCount;

        return members
            .Select(member =>
            {
                var memberId = ResolveMemberId(member);
                var signature = Statistics.SignatureWords.Of(memberId);
                return new SignatureColumn(
                    memberId, ResolveMemberName(member), ColorOfMember(memberId),
                    [.. signature.Words.Take(shown)], [.. signature.Catchphrases.Take(shown)]);
            })
            .ToList();
    }

    private IEnumerable<WordElement> ShownWords(UserMessagesStatistics user) =>
        user.WordsStatistics.WordsCounts.WhereShown(ShowCommonWords, CommonWords);
}
