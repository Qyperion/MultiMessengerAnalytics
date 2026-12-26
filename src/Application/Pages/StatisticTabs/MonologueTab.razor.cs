using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class MonologueTabComponent : StatisticsTabBase
{
    protected MonologueStatistics Monologue => Statistics.MonologueStatistics;

    protected int MinMonologueLength => Monologue.MinMonologueLength;

    protected string NoMonologuesText =>
        $"No monologues {InChatOrPeriod}: a monologue is {NumberFormat.Integer(MinMonologueLength)} or more messages in a row from one author.";

    protected IReadOnlyList<MonologueUserViewModel> UserViewModels =>
        GetOrCompute(nameof(UserViewModels), BuildUserViewModels);
    protected IReadOnlyList<LengthBucketViewModel> BucketViewModels =>
        GetOrCompute(nameof(BucketViewModels), BuildBucketViewModels);
    protected IReadOnlyList<string> BucketUserNames =>
        GetOrCompute(nameof(BucketUserNames), BuildBucketUserNames);

    protected GroupBreakdown MonologueBreakdown => GetOrCompute(nameof(MonologueBreakdown), BuildMonologueBreakdown);

    protected bool HasResults => UserViewModels.Any(r => r.MonologuesCount > 0);

    protected int TotalMonologues => UserViewModels.Sum(r => r.MonologuesCount);
    protected int OverallLongest => UserViewModels.Count == 0 ? 0 : UserViewModels.Max(r => r.LongestMonologueLength);
    protected string TopMonologuistName => RankedMonologuists.FirstOrDefault() is { } top ? MemberDisplayName.OfResult(top.Username, top.UserId) : Placeholder.Missing;

    private List<MonologueUserResult> RankedMonologuists => GetOrCompute(nameof(RankedMonologuists), () => Monologue.UsersResults
        .Where(result => result.MonologuesCount > 0)
        .OrderByDescending(result => result.MonologuesCount)
        .ThenByDescending(result => result.LongestMonologueLength)
        .ToList());

    /// <summary>Count only: the longest run is another unit, so it stays in the table, not on a second axis.</summary>
    protected ApexChartOptions<MonologueUserViewModel> MonologuesPerUserChartOptions =>
        GetOrCompute(nameof(MonologuesPerUserChartOptions), () => BuildMonologuesPerUserChartOptions(ParticipantNoun));

    private static ApexChartOptions<MonologueUserViewModel> BuildMonologuesPerUserChartOptions(string participantNoun) =>
        CreateMemberColumnOptions<MonologueUserViewModel>("Monologues", participantNoun);

    protected string UserColor(MonologueUserViewModel model) =>
        UserColorsPalette.MemberColor(GetUserColorMap(), model.UserId);

    protected readonly ApexChartOptions<LengthBucketViewModel> BucketChartOptions = ShowStackTotals(
        CreateChartOptions<LengthBucketViewModel>(yAxisTitle: "Monologues", xAxisTitle: "Length (messages)", stacked: true));

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        BucketChartOptions.Colors = BucketSeriesGroups.Select(group => group.Color).ToList();
    }

    protected DistributionScaleMode BucketScaleMode
    {
        get => CardView(DistributionScaleMode.Absolute);
        set => KeepCardView(value);
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        if (BucketScaleMode != DistributionScaleMode.Absolute)
            ApplyBucketScale();
    }

    /// <summary>Percent-mode denominator: the grand total, so each stacked segment is a share of the whole.</summary>
    protected int BucketTotal => UserViewModels.Sum(u => u.MonologuesCount);

    protected void ApplyBucketScale()
    {
        ApplyScaleMode(
            BucketChartOptions, BucketScaleMode, "Monologues", BucketViewModels.SelectMany(bucket => bucket.CountsByUser.Values).DefaultIfEmpty().Max());
        // Stacked segments on a log scale don't sum to their cumulative tick, so Log mode shows grouped bars.
        BucketChartOptions.Chart.Stacked = !BucketBarsLabeled;
        ShowStackTotals(BucketChartOptions, show: !BucketBarsLabeled, formatter: ScaleModeLabel(BucketScaleMode));
    }

    protected bool BucketBarsLabeled => BucketScaleMode == DistributionScaleMode.Log;

    private List<MonologueUserViewModel> BuildUserViewModels()
    {
        return InMemberOrder(Monologue.UsersResults, r => r.UserId)
            .Select(r => new MonologueUserViewModel
            {
                UserId = r.UserId,
                Username = MemberDisplayName.OfResult(r.Username, r.UserId),
                MonologuesCount = r.MonologuesCount,
                LongestMonologueLength = r.LongestMonologueLength,
                AverageMonologueLengthText = r.MonologuesCount == 0
                    ? Placeholder.Missing
                    : NumberFormat.Average(r.AverageMonologueLength),
                MonologueMessagesPercentageText = NumberFormat.PercentValue(r.MonologueMessagesPercentage),
            })
            .ToList();
    }

    private List<LengthBucketViewModel> BuildBucketViewModels()
    {
        var groups = BucketSeriesGroups;
        if (groups.Count == 0)
            return [];

        var bucketLabels = groups[0].Members[0].LengthBuckets.Keys.ToList();

        return bucketLabels
            .Select(label => new LengthBucketViewModel
            {
                BucketLabel = label,
                CountsByUser = groups.ToDictionary(
                    group => group.Name,
                    group => group.Members.Sum(member => member.LengthBuckets.TryGetValue(label, out var count) ? count : 0)),
            })
            .ToList();
    }

    private List<string> BuildBucketUserNames() =>
        BucketSeriesGroups.Select(group => group.Name).ToList();

    private List<(string Name, string Color, List<MonologueUserResult> Members)> BucketSeriesGroups =>
        GetOrCompute(nameof(BucketSeriesGroups), BuildBucketSeriesGroups);

    private List<(string Name, string Color, List<MonologueUserResult> Members)> BuildBucketSeriesGroups()
    {
        if (!IsGroup)
            return MemberSeries(InMemberOrder(Monologue.UsersResults.Where(result => result.MonologuesCount > 0), result => result.UserId));

        var (top, tail) = GroupPresentationContext.SplitTopK(RankedMonologuists, TopK);
        var groups = MemberSeries(top);
        if (tail.Count > 0)
            groups.Add((GroupPresentationContext.OthersLabel(tail.Count), UserColorsPalette.Others, [.. tail]));

        return groups;
    }

    private List<(string Name, string Color, List<MonologueUserResult> Members)> MemberSeries(IReadOnlyList<MonologueUserResult> shown)
    {
        var colors = UserColorsPalette.ShownMemberColors(GetUserColorMap(), [.. shown.Select(result => (string?)result.UserId)]);
        return [.. shown.Select((result, index) => (MemberDisplayName.OfResult(result.Username, result.UserId), colors[index], new List<MonologueUserResult> { result }))];
    }

    private GroupBreakdown BuildMonologueBreakdown()
    {
        return GroupPresentationContext.FoldTopK(
            RankedMonologuists,
            ["Monologues", "Longest", "Average", "In monologues %"],
            TopK,
            rowFactory: (result, rank) => new GroupBreakdownRow(
                Rank: rank,
                Name: MemberDisplayName.OfResult(result.Username, result.UserId),
                BarValue: result.MonologuesCount,
                Cells:
                [
                    NumberFormat.Integer(result.MonologuesCount),
                    NumberFormat.Integer(result.LongestMonologueLength),
                    NumberFormat.Average(result.AverageMonologueLength),
                    NumberFormat.PercentValue(result.MonologueMessagesPercentage),
                ],
                IsOthers: false,
                UserId: result.UserId)
            {
                SortValues =
                [
                    result.MonologuesCount,
                    result.LongestMonologueLength,
                    result.AverageMonologueLength,
                    result.MonologueMessagesPercentage,
                ],
            },
            othersCells: tail =>
            {
                int countSum = tail.Sum(result => result.MonologuesCount);
                int longest = tail.Max(result => result.LongestMonologueLength);
                // Weighted by monologue count, not a mean of means; the "In monologues %" cell has no aggregate.
                double weightedAverage = countSum > 0
                    ? tail.Sum(result => result.AverageMonologueLength * result.MonologuesCount) / countSum
                    : 0;
                return [NumberFormat.Integer(countSum), NumberFormat.Integer(longest), NumberFormat.Average(weightedAverage), Placeholder.Missing];
            });
    }
}

public class MonologueUserViewModel
{
    public required string UserId { get; set; }
    public required string Username { get; set; }
    public int MonologuesCount { get; set; }
    public int LongestMonologueLength { get; set; }
    public required string AverageMonologueLengthText { get; set; }
    public required string MonologueMessagesPercentageText { get; set; }
}

public class LengthBucketViewModel
{
    public required string BucketLabel { get; set; }
    public required IReadOnlyDictionary<string, int> CountsByUser { get; set; }
}
