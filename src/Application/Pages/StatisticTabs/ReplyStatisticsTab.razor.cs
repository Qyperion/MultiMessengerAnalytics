using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class ReplyStatisticsTabComponent : StatisticsTabBase
{
    protected ReplyStatistics? ReplyStats => AllUsersStatistics.ReplyStatistics;

    protected string ExplicitRepliesNote =>
        (IsPairOfGroupMembers
            ? "Only explicit replies (reply-to) of these two to each other are counted here; their replies to anyone else in the group are not."
            : "Only explicit replies (reply-to) are counted here, replies to one's own messages included.")
        + " Most messages in a chat reply implicitly, without a reply-to link, so Reply % and the response times cover only a " +
        "fraction of the exchange and understate the real reply speed.";

    protected GroupBreakdown RepliesBreakdown => BuildBreakdown(
        nameof(RepliesBreakdown),
        rankMetric: user => user.ReplyStatistics?.TotalReplies ?? 0,
        columns:
        [
            BreakdownColumn.Sum("Replies", u => u.ReplyStatistics?.TotalReplies ?? 0),
            BreakdownColumn.PerMember("Reply %", u => u.ReplyStatistics?.ReplyPercentage ?? 0, NumberFormat.PercentValue),
            BreakdownColumn.PerMember("Average response time", u => u.ReplyStatistics?.AverageResponseTimeMinutes, DurationFormat.FromMinutes),
        ]);

    private static double? ShownChainLength(ReplyStatistics replies) => replies.TotalReplies > 0 ? replies.AverageReplyChainLength : null;

    protected static string AvgChainLengthText(ReplyStatistics replies) => ChainLengthText(ShownChainLength(replies), NumberFormat.Average);

    protected static string? AvgChainLengthUnit(ReplyStatistics replies) => ShownChainLength(replies) is null ? null : "messages";

    protected static string? LongestChainCaption(ReplyStatistics replies) => replies.MaxReplyChainLength is { } longest
        ? $"longest {NumberFormat.Integer(longest)} messages"
        : null;

    protected string NoResponseTimesText(ReplyStatistics replies) => replies.TotalReplies == 0
        ? "No explicit replies, so there is no response time to chart."
        : $"No reply answers a message {ShownPeriod.InPeriodOr("of the loaded history")}, so there is no response time to chart.";

    protected static bool HasResponseTimeBuckets(ReplyStatistics replies) => replies.ResponseTimeBuckets.Any(bucket => bucket.Count > 0);

    protected IReadOnlyList<ChartPoint> HistogramPoints(ReplyStatistics replies) =>
        GetOrCompute(nameof(HistogramPoints), () => MinuteBucketLabels.Points(replies.ResponseTimeBuckets));

    protected ApexChartOptions<ChartPoint> HistogramOptions(ReplyStatistics replies) => GetOrCompute(nameof(HistogramOptions), () =>
        MarkMedianColumn(
            CreateTimeBucketHistogramOptions("Replies", "Response time bucket", replies.ResponseTimeBuckets),
            [.. HistogramPoints(replies).Select(point => point.X)],
            replies.MedianResponseTimeMinutes is { } median ? BucketIndex.OfMinutes(median, StatisticsConstants.Replies.TimeBuckets) : null,
            replies.MedianResponseTimeMinutes.FormatMinutesAsDuration()));

    protected ResponseLatencyStatistics Latency => Statistics.ResponseLatency;

    /// <summary>Null outside a conversation's statistics page.</summary>
    [CascadingParameter(Name = CascadeNames.StatTabLinks)]
    public StatTabLinks? TabLinks { get; set; }

    // A bot's chat and the chat with oneself have no such tab, so the intro names it only where it is.
    private bool ShowsKillersAndRevivers =>
        TabLinks?.To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.KillerReviverTabKey) is not null;

    protected string LatencyIntro =>
        "Turn-taking speed inside active conversations: whenever the author changes between two consecutive messages " +
        "of one session, the gap is credited to the responder. Answers arriving after a session-long pause re-open " +
        "the conversation and don't count" +
        (ShowsKillersAndRevivers ? " — see Conversations → Killers & revivers for those" : string.Empty) +
        $". Aggregates need at least {StatisticsConstants.ResponseLatency.MinTurnsForMedian} answered turns.";

    // Times known only to the minute chart whole minutes, so a bar never claims seconds the source does not have.
    private double LatencyBarValue(TimeSpan? median) => median is not { } value ? 0
        : TellsSeconds ? Math.Round(value.TotalSeconds, MidpointRounding.ToEven)
        : Math.Floor(value.TotalMinutes);

    protected BarValueUnit LatencyBarUnit => TellsSeconds ? BarValueUnit.Seconds : BarValueUnit.Minutes;

    protected TableStatItem[] LatencyStats =>
    [
        CountStat("Turns answered", stats => LatencyOf(stats)?.TurnsCount ?? 0, tooltip: HintOf(MetricKey.Turn)),
        PairStatRows.MedianTurnResponse(Latency, TellsSeconds),
        Stat("Average response", stats => (LatencyOf(stats)?.MeanResponse).FormatTurnGap(TellsSeconds),
            magnitude: stats => LatencyOf(stats)?.MeanResponse?.TotalMinutes, isDuration: true),
        Stat("Fastest response", stats => (LatencyOf(stats)?.FastestResponse).FormatTurnGap(TellsSeconds),
            magnitude: stats => LatencyOf(stats)?.FastestResponse?.TotalMinutes, isDuration: true),
        Stat("Within 5 min", stats => FormatShare(LatencyOf(stats)?.WithinFiveMinutesPercent),
            magnitude: stats => LatencyOf(stats)?.WithinFiveMinutesPercent),
        Stat("Within 15 min", stats => FormatShare(LatencyOf(stats)?.WithinFifteenMinutesPercent),
            magnitude: stats => LatencyOf(stats)?.WithinFifteenMinutesPercent),
        Stat("Within 30 min", stats => FormatShare(LatencyOf(stats)?.WithinThirtyMinutesPercent),
            magnitude: stats => LatencyOf(stats)?.WithinThirtyMinutesPercent),
        Stat("90th percentile", stats => (LatencyOf(stats)?.Percentile90Response).FormatTurnGap(TellsSeconds),
            tooltip: Percentile90Hint,
            magnitude: stats => LatencyOf(stats)?.Percentile90Response?.TotalMinutes, isDuration: true),
    ];

    private const string Percentile90Hint = "Nine answers out of ten came faster than this.";

    private static string FormatShare(double? percent) =>
        percent is { } value ? NumberFormat.PercentValue(value) : Placeholder.Missing;

    /// <summary><see cref="ResponseLatencyStatistics.UsersResults"/> is already sorted fastest first.</summary>
    protected GroupBreakdown LatencyBreakdown =>
        GetOrCompute(string.Create(CultureInfo.InvariantCulture, $"{nameof(LatencyBreakdown)}:{TopK}"), BuildLatencyBreakdown);

    private GroupBreakdown BuildLatencyBreakdown()
    {
        var ranked = Latency.UsersResults.Where(result => result.MedianResponse is not null).ToList();

        var breakdown = GroupPresentationContext.FoldTopK(
            ranked,
            columnTitles: ["Turns", "Median response", "Average response", "Fastest", "Within 5 min", "Within 15 min", "Within 30 min", "90th percentile"],
            TopK,
            rowFactory: (result, rank) => new GroupBreakdownRow(
                Rank: rank,
                Name: ResolveUserName(result.UserId),
                BarValue: LatencyBarValue(result.MedianResponse),
                Cells:
                [
                    NumberFormat.Integer(result.TurnsCount),
                    result.MedianResponse.FormatTurnGap(TellsSeconds),
                    result.MeanResponse.FormatTurnGap(TellsSeconds),
                    result.FastestResponse.FormatTurnGap(TellsSeconds),
                    FormatShare(result.WithinFiveMinutesPercent),
                    FormatShare(result.WithinFifteenMinutesPercent),
                    FormatShare(result.WithinThirtyMinutesPercent),
                    result.Percentile90Response.FormatTurnGap(TellsSeconds),
                ],
                IsOthers: false,
                UserId: result.UserId)
            {
                SortValues =
                [
                    result.TurnsCount,
                    result.MedianResponse?.TotalSeconds,
                    result.MeanResponse?.TotalSeconds,
                    result.FastestResponse?.TotalSeconds,
                    result.WithinFiveMinutesPercent,
                    result.WithinFifteenMinutesPercent,
                    result.WithinThirtyMinutesPercent,
                    result.Percentile90Response?.TotalSeconds,
                ],
            },
            othersCells: tail =>
            [
                NumberFormat.Integer(tail.Sum(result => result.TurnsCount)),
                Placeholder.Missing,
                Placeholder.Missing,
                Placeholder.Missing,
                Placeholder.Missing,
                Placeholder.Missing,
                Placeholder.Missing,
                Placeholder.Missing,
            ]);

        return breakdown with { ColumnHints = [HintOf(MetricKey.Turn), null, null, null, null, null, null, Percentile90Hint] };
    }

    private ResponseLatencyUserResult? LatencyOf(UserMessagesStatistics stats) =>
        Latency.ResultByUserId.GetValueOrDefault(ResolveMemberId(stats));

    // Not in a chat with a bot, which has no conversation dynamics.
    private string? InitiativePath => TabLinks?.To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.InitiativeTabKey)?.Path;

    protected TableStatItem[] TableStats => GetOrCompute(
        $"{nameof(TableStats)}:{InitiativePath}", () => BuildTableStats(ParticipantNoun.ToLowerInvariant(), InitiativePath));

    private static TableStatItem[] BuildTableStats(string noun, string? initiativePath) =>
    [
        CountStat("Total messages", stats => stats.ReplyStatistics?.TotalMessages ?? 0),
        CountStat("Replies", stats => stats.ReplyStatistics?.TotalReplies ?? 0),
        PairStatRows.ReplyShare,
        CountStat("Non-reply messages", stats => stats.ReplyStatistics?.NonReplyMessagesCount ?? 0,
            tooltip: "Authored messages (text, media, or call) that aren't explicit reply-to messages. Not the same as conversation starters" +
                     (initiativePath is null ? "." : $" — see {initiativePath} for that.")),
        MinutesStat("Average response time", stats => stats.ReplyStatistics?.AverageResponseTimeMinutes,
            tooltip: $"Time between a message and the explicit reply to it. A {noun}'s column covers the replies that {noun} wrote, whoever wrote the original."),
        MinutesStat("Median response time", stats => stats.ReplyStatistics?.MedianResponseTimeMinutes),
        MinutesStat("Fastest response", stats => stats.ReplyStatistics?.FastestResponseTimeMinutes),
        MinutesStat("Slowest response", stats => stats.ReplyStatistics?.SlowestResponseTimeMinutes),
    ];

    private static string ChainLengthText<TLength>(TLength? length, Func<TLength, string> format)
        where TLength : struct =>
        length is { } value ? format(value) : Placeholder.Missing;
}
