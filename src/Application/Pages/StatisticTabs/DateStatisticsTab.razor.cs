using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class DateStatisticsTabComponent : StatisticsTabBase
{
    // A group's members past the top fold into the last stack; a private chat has nobody to fold, so it draws none.
    protected WeekdayHourActivity WeekdayHourActivity => GetOrCompute(nameof(WeekdayHourActivity), () =>
    {
        var colors = SeriesColors;
        return WeekdayHourActivity.Of(
            AllUsersStatistics.DateStatistics,
            [.. SeriesMembers.Select((member, index) => (ResolveMemberName(member), colors[index], member.DateStatistics))],
            restName: GroupPresentationContext.OthersLabel(SeriesTailIds.Count),
            restColor: UserColorsPalette.Others);
    });

    protected bool IsStreakCurrent =>
        AllUsersStatistics.DateStatistics.CurrentStreak is { } streak && ShownPeriod.StillRuns(streak.EndOfPeriod);

    protected string LongestStreakValue => AllUsersStatistics.DateStatistics.MaxPeriodWithMessages is { } streak
        ? NumberFormat.Quantity(streak.PeriodDuration, "day")
        : Placeholder.Missing;

    protected string StreakName => IsStreakCurrent ? "Current streak" : "Last streak";

    protected string StreakTooltip => IsStreakCurrent
        ? "Consecutive active days up to today or yesterday — today is not over yet. 0 for a participant whose last streak ended before."
        : ShownPeriod.IsAllTime
            ? "Consecutive active days ending on the last day that had a message."
            : $"Consecutive active days ending on the last day {ShownPeriod.InPeriod} that had a message.";

    // Under "Current streak" a participant whose own streak has already ended has none.
    protected int StreakDays(UserMessagesStatistics stats) =>
        IsStreakCurrent && !(stats.DateStatistics.CurrentStreak is { } own && ShownPeriod.StillRuns(own.EndOfPeriod))
            ? 0
            : stats.DateStatistics.CurrentStreakDays;

    protected string StreakStart(UserMessagesStatistics stats) =>
        stats.DateStatistics.CurrentStreak is { } streak && StreakDays(stats) > 0
            ? DateFormat.Day(streak.StartOfPeriod)
            : Placeholder.Missing;

    protected TableStatItem[] TableStats =>
        GetOrCompute($"{nameof(TableStats)}:{ShownPeriod.IsAllTime}:{ShownPeriod.ReachesToday}:{IsStreakCurrent}", BuildTableStats);

    private TableStatItem[] BuildTableStats() =>
    [
        Stat("First message date", stats => DateFormat.Day(stats.DateStatistics.FirstMessageDay)),
        Stat("Last message date", stats => DateFormat.Day(stats.DateStatistics.LastMessageDay)),
        DayStat("Communication duration", stats => stats.DateStatistics.CommunicationDuration,
            tooltip: ShownPeriod.IsAllTime
                ? "Total calendar days from the first to the last message, inclusive — counts every day in the span, whether or not it had messages."
                : $"Calendar days {ShownPeriod.InPeriod} that the history covers, inclusive, in the All column; a participant's from their own first to last message {ShownPeriod.InPeriod}."),
        CountStat("Days with messages", stats => stats.DateStatistics.DaysWithMessages),
        CountStat("Days without messages", stats => stats.DateStatistics.DaysWithoutMessages),
        Stat("Average messages per day", stats => NumberFormat.Average(stats.DateStatistics.AvgMessageCountPerDay),
            magnitude: stats => stats.DateStatistics.AvgMessageCountPerDay),
        Stat(" ", _ => string.Empty),
        PeriodStat("Longest streak", stats => stats.DateStatistics.MaxPeriodWithMessages, HintOf(MetricKey.LongestStreak)),
        Stat("Longest streak — first day",
            stats => DateFormat.Day(stats.DateStatistics.MaxPeriodWithMessages?.StartOfPeriod) ?? Placeholder.Missing),
        Stat("Longest streak — last day",
            stats => DateFormat.Day(stats.DateStatistics.MaxPeriodWithMessages?.EndOfPeriod) ?? Placeholder.Missing),
        Stat("  ", _ => string.Empty),
        PeriodStat("Longest silence", stats => stats.DateStatistics.MaxPeriodWithoutMessages, HintOf(MetricKey.LongestSilence)),
        Stat("Longest silence — first day",
            stats => DateFormat.Day(stats.DateStatistics.MaxPeriodWithoutMessages?.StartOfPeriod) ?? Placeholder.Missing),
        Stat("Longest silence — last day",
            stats => DateFormat.Day(stats.DateStatistics.MaxPeriodWithoutMessages?.EndOfPeriod) ?? Placeholder.Missing),
        Stat("   ", _ => string.Empty),
        DayStat(StreakName, stats => StreakDays(stats), tooltip: StreakTooltip),
        Stat($"{StreakName} start", StreakStart)
    ];

    private static TableStatItem DayStat(string name, Func<UserMessagesStatistics, long> days, string? tooltip = null) =>
        new(name, stats => NumberFormat.Quantity(days(stats), "day"), tooltip, stats => days(stats), IsDuration: true);

    private static TableStatItem PeriodStat(string name, Func<UserMessagesStatistics, TimePeriod?> period, string tooltip) =>
        Stat(name,
            stats => period(stats) is { } days ? NumberFormat.Quantity(days.PeriodDuration, "day") : Placeholder.Missing,
            tooltip: tooltip,
            magnitude: stats => period(stats)?.PeriodDuration, isDuration: true);

    protected GroupBreakdown DateBreakdown => BuildBreakdown(
        nameof(DateBreakdown),
        rankMetric: user => user.CountStatistics.MessagesCount,
        columns:
        [
            BreakdownColumn.Sum("Messages", m => m.CountStatistics.MessagesCount),
            BreakdownColumn.PerMemberCount("Active days", m => m.DateStatistics.DaysWithMessages),
            new("First", members => DateFormat.Day(members.Min(m => m.DateStatistics.FirstMessageDay)),
                SortValue: m => m.DateStatistics.FirstMessageDate.Ticks),
            new("Last", members => DateFormat.Day(members.Max(m => m.DateStatistics.LastMessageDay)),
                SortValue: m => m.DateStatistics.LastMessageDate.Ticks),
        ]);

    /// <summary>Null outside a conversation's statistics page, and for a bot, whose page has no Synchrony.</summary>
    [CascadingParameter(Name = CascadeNames.StatTabLinks)]
    public StatTabLinks? TabLinks { get; set; }

    protected StatTabLink? PolarChartLink =>
        TabLinks?.To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.SynchronyTabKey);

    protected string PolarChartMembers => IsGroup
        ? ChartedMembers.Of(GroupPresentationContext.OverlayTopK, UsersStatistics.Count).InSentence
        : "both sides";

    protected const string ReadFirstDayText = "Read the first day";
    protected const string ReadDayAfterText = "Read the day after";

    protected StreakPeriodsView PeriodsView
    {
        get => CardView(StreakPeriodsView.Timeline);
        set => KeepCardView(value);
    }

    protected static IReadOnlyList<int> TopPeriodsCounts { get; } =
        [StatisticsDisplayConstants.Dates.TopPeriodsCount, StatisticsDisplayConstants.Dates.MoreTopPeriodsCount];

    protected int ShownPeriodsCount
    {
        get => CardView(StatisticsDisplayConstants.Dates.TopPeriodsCount);
        set => KeepCardView(value);
    }

    protected IReadOnlyList<PeriodRow> TopStreaks => GetOrCompute(string.Create(CultureInfo.InvariantCulture, $"{nameof(TopStreaks)}:{ShownPeriodsCount}"), () =>
        BuildPeriodRows(AllUsersStatistics.DateStatistics.TopPeriodsWithMessages, ShownPeriodsCount, streak => ContextReadingFrom(
            FirstMessageIdOn(streak.StartOfPeriod), $"Streak of {NumberFormat.Quantity(streak.PeriodDuration, "day")}")));

    // A silence that runs to the end of the shown messages has no day after it to read.
    protected IReadOnlyList<PeriodRow> TopSilences => GetOrCompute(string.Create(CultureInfo.InvariantCulture, $"{nameof(TopSilences)}:{ShownPeriodsCount}"), () =>
        BuildPeriodRows(AllUsersStatistics.DateStatistics.TopPeriodsWithoutMessages, ShownPeriodsCount, silence => ContextReadingFrom(
            FirstMessageIdOn(silence.EndOfPeriod.AddDays(1)), $"After {NumberFormat.Quantity(silence.PeriodDuration, "day")} of silence")));

    private static IReadOnlyList<PeriodRow> BuildPeriodRows(
        IReadOnlyList<TimePeriod> periods, int count, Func<TimePeriod, ConversationTarget?> targetOf) =>
        periods
            .Take(count)
            .Select((period, index) => new PeriodRow(
                index + 1,
                PeriodLabel.DayRange(period),
                period.PeriodDuration,
                targetOf(period),
                period))
            .ToList();

    protected StreakTimelineModel Timeline => GetOrCompute(string.Create(CultureInfo.InvariantCulture, $"{nameof(Timeline)}:{ShownPeriodsCount}"), () => new StreakTimelineModel(
        MonthlyMessages, [.. TopStreaks.Select(row => row.Period)], [.. TopSilences.Select(row => row.Period)]));

    private IReadOnlyList<ActivityPoint> MonthlyMessages =>
        MessagesOverTime(ActivityChartGrouping.Month).FirstOrDefault(series => series.UserId is null)?.Points ?? [];

    // A band opens what its table row links to.
    protected void ShowBand(StreakTimelineBand band)
    {
        var rows = band.Kind == StreakBandKind.Streak ? TopStreaks : TopSilences;
        if (band.Index < rows.Count && rows[band.Index].Target is { } target)
            ContextPanel.Show(target);
    }

    private string? FirstMessageIdOn(DateTime day) => FirstMessageIdByDay.GetValueOrDefault(day);

    // Walked in the panel's reading order, so a day's first message is the one the panel puts at the top.
    private IReadOnlyDictionary<DateTime, string> FirstMessageIdByDay => GetOrCompute(nameof(FirstMessageIdByDay), () =>
    {
        var dayBoundary = Statistics.Configuration.DayBoundary;
        var conversation = ConversationIndex.Of(Statistics.Messages);
        var firstIds = new Dictionary<DateTime, string>();
        for (int position = 0; position < conversation.Count; position++)
            firstIds.TryAdd(dayBoundary.DayOf(conversation[position].Date), conversation[position].MessageId);
        return (IReadOnlyDictionary<DateTime, string>)firstIds;
    });
}

public sealed record PeriodRow(int Rank, string Range, int Days, ConversationTarget? Target, TimePeriod Period);

public enum StreakPeriodsView
{
    Timeline,
    Table,
}
