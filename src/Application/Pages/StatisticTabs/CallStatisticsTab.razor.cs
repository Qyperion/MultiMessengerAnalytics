using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <summary>Not offered when the source has no calls.</summary>
public class CallStatisticsTabComponent : StatisticsTabBase
{
    protected string NoCallsText => $"No calls {InChatOrPeriod}.";

    protected IReadOnlyList<CallTypeShare> CallTypeShares =>
        GetOrCompute(nameof(CallTypeShares), GetCallTypeShares);

    /// <summary>Every outcome the source tells, a zero too, so the fixed palette stays aligned to the labels.</summary>
    protected IReadOnlyList<CallTypesViewModel> CallOutcomeViewModels =>
        GetOrCompute(nameof(CallOutcomeViewModels), GetCallOutcomeViewModels);

    protected GroupBreakdown CallsBreakdown => BuildBreakdown(
        nameof(CallsBreakdown),
        rankMetric: user => user.CallStatistics.TotalCallsCount,
        columns:
        [
            BreakdownColumn.Sum("Calls", u => u.CallStatistics.TotalCallsCount),
            BreakdownColumn.Sum("Completed", u => u.CallStatistics.CompletedCallsCount),
            BreakdownColumn.Sum("Missed", u => u.CallStatistics.MissedCallsCount),
            .. ShownIf(TellsDeclinedCalls, BreakdownColumn.Sum("Declined", u => u.CallStatistics.DeclinedCallsCount)),
            .. ShownIf(TellsCallDurations,
                KnownDurationColumn("Duration", calls => calls.DurationsUnknown, calls => calls.TotalDurationSeconds)),
        ]);

    /// <summary>A member whose every length is unknown reads <see cref="BreakdownColumn.BlankCell"/>, not "0s", and sorts last.</summary>
    private static BreakdownColumn KnownDurationColumn(
        string title, Func<CallStatistics, bool> durationsUnknown, Func<CallStatistics, long> seconds) =>
        new(title,
            members => members.All(member => durationsUnknown(member.CallStatistics))
                ? BreakdownColumn.BlankCell
                : DurationFormat.FromSeconds(members.Sum(member => seconds(member.CallStatistics))),
            SortValue: member => durationsUnknown(member.CallStatistics) ? null : seconds(member.CallStatistics));

    protected GroupBreakdown GroupCallsBreakdown => BuildBreakdown(
        nameof(GroupCallsBreakdown),
        rankMetric: user => user.CallStatistics.GroupCallsCount,
        columns:
        [
            BreakdownColumn.Sum("Group calls", u => u.CallStatistics.GroupCallsCount),
            .. ShownIf(TellsGroupCallDurations,
                KnownDurationColumn("Total duration", calls => calls.GroupCallDurationsUnknown, calls => calls.GroupCallsDurationSeconds)),
        ]);

    protected string GroupCallsSummary
    {
        get
        {
            var stats = AllUsersStatistics.CallStatistics;
            List<string> parts = [NumberFormat.Quantity(stats.GroupCallsCount, "group call")];
            if (TellsGroupCallDurations)
            {
                parts.Add($"{DurationFormat.FromSeconds(stats.GroupCallsDurationSeconds)} total");
                parts.Add($"{DurationFormat.FromSeconds(stats.AverageGroupCallDurationSeconds)} average");
            }

            if (stats.LeftOpenGroupCallsCount > 0)
                parts.Add($"{NumberFormat.Integer(stats.LeftOpenGroupCallsCount)} left open for over a day" +
                          (TellsGroupCallDurations ? ", out of the total and average" : ""));
            if (stats.StillOpenGroupCallsCount > 0)
                parts.Add($"{NumberFormat.Integer(stats.StillOpenGroupCallsCount)} with no end {InChatOrPeriod}");

            return string.Join(" · ", parts);
        }
    }

    protected IReadOnlyList<CallsTimelineViewModel> CallsTimelineViewModels =>
        GetOrCompute(nameof(CallsTimelineViewModels), GetCallsTimelineViewModels);
    protected bool HasTimeline => CallsTimelineViewModels.Count > 0;

    protected bool HasAnyCalls => HasOneToOneCalls || HasGroupCalls;

    protected bool HasCallsOrInvites => HasAnyCalls || HasGroupCallInvites;

    private GroupCallInviteStatistics GroupCallInvites => Statistics.GroupCallInvites;

    protected bool HasGroupCallInvites => GroupCallInvites.InvitesCount > 0;

    protected string GroupCallInvitesNote =>
        $"{NumberFormat.Quantity(GroupCallInvites.InvitesCount, "invite")} to a running group call {InChatOrPeriod}, by who sent them.";

    public sealed record GroupCallInviterRow(string? UserId, string Name, int Invites, string First, string Last);

    protected IReadOnlyList<GroupCallInviterRow> GroupCallInviterRows => GetOrCompute(nameof(GroupCallInviterRows), () =>
        (IReadOnlyList<GroupCallInviterRow>)GroupCallInvites.ByInviter
            .Select(inviter => new GroupCallInviterRow(
                inviter.UserId,
                inviter.UserId is { } userId ? ResolveMemberOrRosterName(userId) : "Unknown",
                inviter.Invites,
                DayLabel(inviter.First),
                DayLabel(inviter.Last)))
            .ToList());

    protected bool HasOneToOneCalls => AllUsersStatistics.CallStatistics.TotalCallsCount > 0;

    protected bool HasTimedCalls => AllUsersStatistics.CallStatistics.TimedCallsCount > 0;

    protected string NoDurationsText => AllUsersStatistics.CallStatistics.DurationsUnknown
        ? "No answered call has a known length, so there are no durations to chart."
        : "No call was answered, so there are no durations to chart.";

    protected bool ShowsDurationDistribution => !IsGroup && TellsCallDurations;

    protected int DurationDistributionSpan =>
        HasTimeline ? StatisticsDisplayConstants.GridSpans.HalfRow : StatisticsDisplayConstants.GridSpans.FullRow;

    protected int TimelineSpan =>
        ShowsDurationDistribution ? StatisticsDisplayConstants.GridSpans.HalfRow : StatisticsDisplayConstants.GridSpans.FullRow;

    // A source may tell the length of a call between two and not of a group's (Messenger).
    private bool TellsGroupCallDurations => TellsCallDurations && AllUsersStatistics.CallStatistics.TimedGroupCallsCount > 0;

    protected bool HasGroupCalls => IsGroup && AllUsersStatistics.CallStatistics.GroupCallsCount > 0;

    protected CallMap CallsMap => GetOrCompute(nameof(CallsMap), BuildCallMap);

    protected bool HasCallMap => CallsMap.Points.Count >= StatisticsDisplayConstants.Calls.MapMinCalls;

    protected string CallMapNote => GetOrCompute(nameof(CallMapNote), () =>
        (CallersByShape is var (first, second)
            ? $"● {ResolveMemberName(first)} called · ◆ {ResolveMemberName(second)} called. "
            : "")
        + (TellsCallDurations ? "The bigger the mark, the longer the call. " : "")
        + (Statistics.Configuration.DayBoundary == DayBoundary.Midnight ? "" : "A call after midnight stays with its evening. ")
        + "Click a call to read the conversation around it.");

    protected void ShowCall(CallMapPoint call)
    {
        if (ContextAt(call.MessageId, call.TooltipLines[1]) is { } target)
            ContextPanel.Show(target);
    }

    // Two shapes tell two callers apart; a group names the caller in the tooltip only.
    private (UserMessagesStatistics First, UserMessagesStatistics Second)? CallersByShape =>
        !IsGroup && UsersStatistics is [var first, var second] ? (first, second) : null;

    private CallMap BuildCallMap()
    {
        var names = Statistics.ParticipantsStatistics
            .ToDictionary(ResolveMemberId, ResolveMemberName);
        return CallMap.Of(
            AllUsersStatistics.CallStatistics.Calls,
            Statistics.Configuration.DayBoundary,
            callerId => names.GetValueOrDefault(callerId, callerId),
            CallersByShape is var (_, second) ? ResolveMemberId(second) : null,
            TellsCallKinds,
            TellsCallDurations);
    }

    protected bool TellsCallKinds => Tells(SourceData.CallKinds);

    protected bool TellsDeclinedCalls => Tells(SourceData.DeclinedCalls);

    protected bool TellsCallDurations => Tells(SourceData.CallDurations);

    // Invites alone leave nothing of a call out.
    protected string? CallsNote =>
        HasAnyCalls ? MissingNote(SourceData.CallKinds | SourceData.DeclinedCalls | SourceData.CallDurations) : null;

    protected string MissedSeriesName => TellsDeclinedCalls ? "Missed or declined" : "Missed";

    private string MissedSeriesColor => TellsDeclinedCalls ? CallOutcomeColors.MissedOrDeclined : CallOutcomeColors.Missed;

    // Without durations a call counts as completed because it was answered, not because it lasted.
    private static readonly TableStatItem AnsweredStat = CountStat("Completed",
        stats => stats.CallStatistics.CompletedCallsCount, tooltip: "Calls the callee answered.");

    private static readonly TableStatItem CompletedStat = CountStat("Completed",
        stats => stats.CallStatistics.CompletedCallsCount,
        tooltip: "Calls that connected; the duration rows count only those whose length is known.");

    protected IReadOnlyList<TableStatItem> TableStats => GetOrCompute(nameof(TableStats), BuildTableStats);

    private TableStatItem[] BuildTableStats() =>
    [
        PairStatRows.TotalCalls,
        .. ShownIf(TellsCallKinds,
            CountStat("Audio calls", stats => stats.CallStatistics.AudioCallsCount),
            CountStat("Video calls", stats => stats.CallStatistics.VideoCallsCount)),
        TellsCallDurations ? CompletedStat : AnsweredStat,
        CountStat("Missed", stats => stats.CallStatistics.MissedCallsCount,
            tooltip: "Unanswered calls: an explicit missed end, or a zero-duration call without an end reason."),
        .. ShownIf(TellsDeclinedCalls,
            CountStat("Declined", stats => stats.CallStatistics.DeclinedCallsCount,
                tooltip: "Calls the callee actively rejected (busy).")),
        TableStatItem.Measure("Missed rate", stats => stats.CallStatistics.MissedCallRate, NumberFormat.Percent,
            "Share of this caller's attempts that went unanswered."),
        .. ShownIf(TellsCallDurations,
            DurationStat("Total duration", stats => KnownSeconds(stats, calls => calls.TotalDurationSeconds))),
        .. ShownIf(TellsCallDurations && TellsCallKinds,
            DurationStat("Audio duration", stats => KnownSeconds(stats, calls => calls.AudioCallsDurationSeconds)),
            DurationStat("Video duration", stats => KnownSeconds(stats, calls => calls.VideoCallsDurationSeconds))),
        .. ShownIf(TellsCallDurations,
            DurationStat("Average duration", stats => stats.CallStatistics.AverageCallDurationSeconds),
            DurationStat("Longest call", stats => stats.CallStatistics.LongestCallDurationSeconds),
            DurationStat("Shortest call", stats => stats.CallStatistics.ShortestCallDurationSeconds)),
    ];

    private static double? KnownSeconds(UserMessagesStatistics stats, Func<CallStatistics, long> seconds) =>
        stats.CallStatistics.DurationsUnknown ? null : seconds(stats.CallStatistics);

    private const string AudioCallColor = SeriesColorsPalette.FirstCategory;
    private const string VideoCallColor = SeriesColorsPalette.SecondCategory;

    protected ApexChartOptions<CallTypesViewModel> OutcomeDonutOptions => GetOrCompute(nameof(OutcomeDonutOptions), () =>
        CreateCircularChartOptions<CallTypesViewModel>(
            TellsDeclinedCalls
                ? [CallOutcomeColors.Completed, CallOutcomeColors.Missed, CallOutcomeColors.Declined]
                : [CallOutcomeColors.Completed, CallOutcomeColors.Missed],
            donutTotalLabel: "Calls"));

    protected ApexChartOptions<ChartPoint> DurationDistributionOptions => GetOrCompute(nameof(DurationDistributionOptions), () =>
        ShowStackTotals(CreateChartOptions<ChartPoint>(
            SeriesColors,
            yAxisTitle: DurationDistributionAxisTitle,
            xAxisTitle: "Call length",
            stacked: true)));

    // The bars stand on the calls whose length is known, fewer than the Completed row where a call kept none.
    protected string DurationDistributionAxisTitle =>
        AllUsersStatistics.CallStatistics is var calls && calls.TimedCallsCount < calls.CompletedCallsCount
            ? "Calls with a known length"
            : "Completed calls";

    protected ApexChartOptions<CallsTimelineViewModel> TimelineChartOptions =>
        GetOrCompute(nameof(TimelineChartOptions), CreateTimelineChartOptions);

    private ApexChartOptions<CallsTimelineViewModel> CreateTimelineChartOptions()
    {
        var options = CreateChartOptions<CallsTimelineViewModel>(
            TellsCallKinds
                ? [AudioCallColor, VideoCallColor, MissedSeriesColor]
                : [CallOutcomeColors.Completed, MissedSeriesColor],
            yAxisTitle: "Calls",
            xAxisTitle: "Month",
            stacked: true);
        // A private dialog shows the timeline beside the duration histogram; a group, or a source without call
        // durations, gives it the full row.
        UseSparsePeriodLabels(options, CallsTimelineViewModels.Count, ActivityChartGrouping.Month, halfWidth: ShowsDurationDistribution);
        return MarkPartialPeriods(options, TimelinePartialPeriods);
    }

    protected PartialPeriodMarks TimelinePartialPeriods => GetOrCompute(nameof(TimelinePartialPeriods), () =>
        MonthlyPartialPeriods(CallsTimelineViewModels.Select(month => month.MonthStart)));

    private List<CallTypeShare> GetCallTypeShares()
    {
        var callStats = AllUsersStatistics.CallStatistics;
        (string Name, int Count, string Color)[] types =
        [
            ("Audio calls", callStats.AudioCallsCount, AudioCallColor),
            ("Video calls", callStats.VideoCallsCount, VideoCallColor),
        ];
        return types
            .Where(type => type.Count > 0)
            .Select(type => new CallTypeShare(
                type.Name, type.Count, type.Color, ProportionBarComponent.Percent(type.Count, callStats.TotalCallsCount)))
            .ToList();
    }

    private List<CallTypesViewModel> GetCallOutcomeViewModels()
    {
        var callStats = AllUsersStatistics.CallStatistics;
        return
        [
            new CallTypesViewModel { Name = "Completed", Value = callStats.CompletedCallsCount },
            new CallTypesViewModel { Name = "Missed", Value = callStats.MissedCallsCount },
            .. ShownIf(TellsDeclinedCalls, new CallTypesViewModel { Name = "Declined", Value = callStats.DeclinedCallsCount }),
        ];
    }

    private List<CallsTimelineViewModel> GetCallsTimelineViewModels() =>
        ShownPeriod.StepsOf(MonthAxis.Fill(AllUsersStatistics.CallStatistics.MonthlyCalls, month => (month.Year, month.Month)), month => month.Month)
            .Select(month => new CallsTimelineViewModel
            {
                MonthStart = month.Month,
                MonthLabel = PeriodLabel.Month(month.Month),
                AudioCount = month.Point?.CompletedAudioCount ?? 0,
                VideoCount = month.Point?.CompletedVideoCount ?? 0,
                MissedOrDeclinedCount = month.Point?.MissedOrDeclinedCount ?? 0,
            })
            .ToList();
}

public sealed record CallTypeShare(string Name, int Count, string Color, double Percent);

public class CallTypesViewModel
{
    public required string Name { get; set; }
    public int Value { get; set; }
}

public class CallsTimelineViewModel
{
    public required DateTime MonthStart { get; set; }
    public required string MonthLabel { get; set; }
    public int AudioCount { get; set; }
    public int VideoCount { get; set; }
    public int MissedOrDeclinedCount { get; set; }
}
