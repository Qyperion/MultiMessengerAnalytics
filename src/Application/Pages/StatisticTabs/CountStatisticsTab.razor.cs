using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Takeaways;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class CountStatisticsTabComponent : StatisticsTabBase
{
    protected CountStatistics AllCountStat => AllUsersStatistics.CountStatistics;
    protected MediaStatistics AllMediaStat => AllUsersStatistics.MediaStatistics;
    protected IReadOnlyList<CountStatistics> TopAllMsgStat => AllUsersStatistics.TopCountStatistics;

    protected string AverageMessageLengthText =>
        AllCountStat.MeanMessageLength is { } length ? NumberFormat.Average(length) : Placeholder.Missing;

    protected string? AverageMessageLengthUnit => AllCountStat.MeanMessageLength is null ? null : "chars";

    // A pair of group members has no private chat of its own.
    protected bool ShowsGroupsInCommon => !IsGroup && !IsPairOfGroupMembers && !IsSavedMessages;

    /// <summary>Said here for the tabs that are not offered at all, and for what this tab itself leaves out.</summary>
    protected string? LeftOutNote => MissingNote(
        SourceData.Forwards
        | (IsPairOfGroupMembers ? SourceData.None : SourceData.Edits | SourceData.Reactions)
        | (IsGroup || IsPairOfGroupMembers || IsSavedMessages ? SourceData.None : SourceData.Calls)
        | (IsGroup ? SourceData.ReplyLinks : SourceData.None));

    /// <summary>Off for a group's pair slice: analyzed as a private chat, yet shown on the group's page.</summary>
    [Parameter] public bool ShowKeyTakeaways { get; set; } = true;

    private IReadOnlyList<Takeaway> TakeawayFacts =>
        GetOrCompute(nameof(TakeawayFacts), () => new KeyTakeaways(Statistics).Items);

    // Worded per render, not memoized with the facts, so the numbers track the per-circuit regional format.
    protected IReadOnlyList<TakeawaySentence> Takeaways => TakeawayFacts
        .Select(takeaway => TakeawayWriter.Write(
            takeaway, memberId => ResolveMemberName(GetUserStatistics(memberId)), ShownPeriod, Statistics.Configuration))
        .ToList();

    protected ApexChartOptions<UserMessagesStatistics> RatioMessagesDonutOptions => GetOrCompute(nameof(RatioMessagesDonutOptions), () =>
        CreateCircularChartOptions<UserMessagesStatistics>(colors: SeriesColors));

    protected IReadOnlyList<AverageLengthEntry> AverageMessageLengths => GetOrCompute(nameof(AverageMessageLengths), () =>
        (IReadOnlyList<AverageLengthEntry>)UsersStatistics
            .Select(user => new AverageLengthEntry(
                ResolveMemberName(user), ColorOfMember(ResolveMemberId(user)), user.CountStatistics.MeanMessageLength))
            .ToList());

    protected ApexChartOptions<UserMessagesStatistics> RatioCharsDonutOptions => GetOrCompute(nameof(RatioCharsDonutOptions), () =>
        CreateCircularChartOptions<UserMessagesStatistics>(colors: SeriesColors));

    protected ApexChartOptions<ChartPoint> MessagesDistributionByCountOptions => GetOrCompute(nameof(MessagesDistributionByCountOptions), () =>
        CreateChartOptions<ChartPoint>(
            colors: SeriesColors,
            xAxisTitle: "Message length",
            yAxisTitle: "Messages"));

    protected ApexChartOptions<ChartPoint> MessagesDistributionByPercentOptions => GetOrCompute(nameof(MessagesDistributionByPercentOptions), () =>
        WithShareTooltip(CreateChartOptions<ChartPoint>(
            colors: SeriesColors,
            xAxisTitle: "Message length",
            yAxisTitle: "Messages %")));

    protected AsymmetryProfile? Asymmetry => GetOrCompute(nameof(Asymmetry), () =>
        IsGroup ? null : AsymmetryProfile.Of(AsymmetryMetrics.Of(Statistics.ResponseLatency, TellsSeconds), Statistics.UsersStatistics));

    protected IReadOnlyList<OverviewStatsSection> StatsSections =>
    [
        new("Counts",
        [
            PairStatRows.Messages,
            .. ShownIf(Tells(SourceData.Forwards),
                CountStat("Forwarded", s => s.CountStatistics.ForwardedMessagesCount), PairStatRows.ForwardedShare),
            CountStat("Lines", s => s.CountStatistics.LinesCount, HintOf(MetricKey.Lines)),
            CountStat("Words", s => s.CountStatistics.WordsCount),
            PairStatRows.Chars,
        ]),
        new("Length distribution",
        [
            CountStat("Text messages", s => s.CountStatistics.TextMessagesCount,
                tooltip: "Non-forwarded messages that contain text — the base for the percentages below."),
            CountStat($"Micro ({ThresholdFormat.MicroUnder(Statistics.Configuration)})", s => s.CountStatistics.MicroMessagesCount),
            PairStatRows.MicroShare,
            CountStat($"Long ({ThresholdFormat.LongFrom(Statistics.Configuration)})", s => s.CountStatistics.LongMessagesCount),
            PairStatRows.LongShare,
            TableStatItem.Measure("Writing effort (0–1)", s => s.CountStatistics.EffortIndex, NumberFormat.Decimal3,
                tooltip: HintOf(MetricKey.WritingEffort)),
        ]),
        new("Message length",
        [
            TableStatItem.Measure("Mode", s => s.CountStatistics.ModeMessageLength, NumberFormat.Integer,
                tooltip: "The most common message length, in characters."),
            TableStatItem.Measure("Median", s => s.CountStatistics.MedianMessageLength, NumberFormat.Median),
            PairStatRows.AverageMessageLength,
        ]),
        new("Word length",
        [
            TableStatItem.Measure("Mode", s => s.CountStatistics.ModeWordLength, NumberFormat.Integer,
                tooltip: "The most common word length, in characters."),
            TableStatItem.Measure("Median", s => s.CountStatistics.MedianWordLength, NumberFormat.Integer),
            TableStatItem.Measure("Average", s => s.CountStatistics.MeanWordLength, NumberFormat.Average),
        ]),
        new("Vocabulary",
        [
            PairStatRows.DistinctWords(HintOf(MetricKey.DistinctWords)),
            Stat("Vocabulary richness",
                s => s.CountStatistics.VocabularyRichness is { } richness ? NumberFormat.Decimal3(richness) : Placeholder.Missing,
                tooltip: HintOf(MetricKey.VocabularyRichness),
                magnitude: s => s.CountStatistics.VocabularyRichness),
        ]),
    ];

    protected int TopCount => Statistics.UsersStatistics.Any()
        ? Statistics.UsersStatistics.Max(x => x.TopCountStatistics.Count)
        : 0;

    protected TableItem[] TopCountEnumeration => Enumerable.Range(0, TopCount).Select(x => new TableItem(x)).ToArray();

    protected IReadOnlyList<LeaderboardRow> Leaderboard => RankedMembers(nameof(Leaderboard), member => new LeaderboardRow(
        Rank: member.Rank,
        Name: member.Name,
        Messages: member.Messages,
        Share: member.Share,
        Words: member.Statistics.CountStatistics.WordsCount,
        Chars: member.Statistics.CountStatistics.CharsCount,
        MeanMessageLength: member.Statistics.CountStatistics.MeanMessageLength,
        MediaCount: member.Statistics.MediaStatistics.TotalMediaCount,
        UserId: ResolveMemberId(member.Statistics)));

    protected OwnerInGroup? Owner => GetOrCompute(nameof(Owner), () => OwnerInGroup.Of(Statistics, Leaderboard, OwnerId));

    protected IReadOnlyList<LeaderboardRow> TopContributors =>
        GetOrCompute(nameof(TopContributors), () => Leaderboard.Take(TopK).ToList());

    protected int TopContributorsChartHeight => RankedBarChartHeight(TopContributors.Count);

    protected string TopContributorColor(LeaderboardRow row) => TopContributorColors.GetValueOrDefault(row, UserColorsPalette.Others);

    private IReadOnlyDictionary<LeaderboardRow, string> TopContributorColors => GetOrCompute(nameof(TopContributorColors), () =>
    {
        var colors = UserColorsPalette.ShownMemberColors(GetUserColorMap(), [.. TopContributors.Select(row => row.UserId)]);
        return (IReadOnlyDictionary<LeaderboardRow, string>)TopContributors.Zip(colors).ToDictionary(pair => pair.First, pair => pair.Second);
    });

    protected ApexChartOptions<LeaderboardRow> TopContributorsChartOptions =>
        GetOrCompute(nameof(TopContributorsChartOptions), BuildTopContributorsChartOptions);

    private ApexChartOptions<LeaderboardRow> BuildTopContributorsChartOptions()
    {
        var options = CreateRankedBarOptions<LeaderboardRow>([UserColorsPalette.Primary], "Member", "Messages");
        FitNameAxis(options, TopContributors.Select(row => row.Name));
        UseWholeNumberTicks(options, TopContributors.Select(row => (double)row.Messages));
        return options;
    }
}
