using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class MemberDynamicsTabComponent : StatisticsTabBase, IGroupOnlyTab
{
    protected string? LeftOutNote => MissingNote(
        SourceData.Roster | SourceData.RosterJoins | SourceData.MemberEvents | (HasNewcomers ? SourceData.ReplyLinks : SourceData.None));

    protected bool TellsMemberEvents => Tells(SourceData.MemberEvents);

    /// <summary>A newcomer is known from a join event or from a join date in the member list.</summary>
    protected bool ShowsNewcomers => TellsMemberEvents || Tells(SourceData.RosterJoins);

    protected static string MessagesInWindowTitle =>
        $"Messages in first {NumberFormat.Quantity(StatisticsConstants.MemberDynamics.NewcomerWindowDays, "day")}";

    public sealed record GrowthPoint(DateTime Date, int Cumulative);

    /// <param name="Sequence">Keys the row: one person's two joins of a day may read the same in every other field.</param>
    /// <param name="GotReply">Null when the join predates the loaded history.</param>
    /// <param name="MessagesInWindow">Null when the join predates the loaded history.</param>
    public sealed record NewcomerRow(
        int Sequence, string UserId, string Name, DateTime JoinDate, DateTime? FirstMessage, string TimeToFirst,
        bool JoinedBeforeHistory, bool? GotReply, int? MessagesInWindow, bool SpokeUp)
    {
        // A newcomer who never posted had no first message to reply to, so the cell reads "no data", not "no".
        public string GotReplyMark => !SpokeUp || GotReply is not { } gotReply ? Placeholder.Missing : gotReply ? "✓" : "✗";

        public string MessagesInWindowText => MessagesInWindow is { } count ? NumberFormat.Integer(count) : Placeholder.Missing;
    }

    /// <param name="HasLeft">The author is no longer among the group's members, whatever their quiet.</param>
    public sealed record RecencyRow(string UserId, string Name, DateTime LastActive, int DaysQuiet, RecencyClass Recency, bool HasLeft)
    {
        public string Status => HasLeft ? RecencyStyle.LeftLabel : RecencyStyle.Label(Recency);

        public AntDesign.TagColor StatusColor => HasLeft ? RecencyStyle.LeftTagColor : RecencyStyle.TagColor(Recency);
    }

    public sealed record RecencySlice(string Label, int Count, string Color);

    private const string SilentColor = UserColorsPalette.Others;

    /// <summary>A label on a thinner slice runs into its neighbour's.</summary>
    private const double SmallestLabeledSliceShare = 0.04;

    private const double FullTurnDegrees = 360;

    protected const string GrowthCaption =
        "Relative to the first recorded event; the history may not include all membership changes, so the curve " +
        "shows movement since tracking began, not the absolute member count.";

    private MemberDynamicsStatistics Dynamics => Statistics.MemberDynamics;

    protected int JoinedCount => Statistics.Membership?.JoinedCount ?? 0;
    protected int LeftCount => Statistics.Membership?.LeftCount ?? 0;

    protected bool HasGrowth => Dynamics.NetChangePoints.Count > 0;

    /// <summary>The count holds from the last recorded change to the day of the last message, so the line does not stop
    /// short of the chat's end as if the group ended with that change.</summary>
    protected IReadOnlyList<GrowthPoint> GrowthCurve => GetOrCompute(nameof(GrowthCurve), () =>
    {
        List<GrowthPoint> curve = [.. Dynamics.NetChangePoints.Select(point => new GrowthPoint(point.Date, point.CumulativeNet))];
        if (curve is [.., var last] && Dynamics.LastMessageDay is { } lastMessageDay && lastMessageDay > last.Date)
            curve.Add(last with { Date = lastMessageDay });
        return curve;
    });

    private bool GrowthHeldToTheEnd => GrowthCurve.Count > Dynamics.NetChangePoints.Count;

    protected ApexChartOptions<GrowthPoint> GrowthChartOptions => GetOrCompute(nameof(GrowthChartOptions), () =>
    {
        var options = CreateChartOptions<GrowthPoint>(
            colors: [UserColorsPalette.Primary], yAxisTitle: "Net members", xAxisTitle: "Date");
        options.Stroke = new Stroke { Curve = Curve.Stepline, Width = 2 };
        options.Markers = new Markers
        {
            Size = 4,
            // Nothing happened on the last day the count is held to: a dot there would read as one more change.
            Discrete = GrowthHeldToTheEnd ? [new MarkersDiscrete { SeriesIndex = 0, DataPointIndex = GrowthCurve.Count - 1, Size = 0 }] : null,
        };
        UseDateTimeAxis(options, GrowthCurve.Count);
        UseWholeNumberValueAxis(options, GrowthCurve.Select(point => (double)point.Cumulative));
        // Left alone, ApexCharts starts a count of 6 to 11 at 6, and a rise from 6 to 7 reads as a doubling.
        if (options.Yaxis is [var valueAxis, ..] && GrowthCurve.Count > 0)
            valueAxis.Min ??= Math.Min(0, GrowthCurve.Min(point => point.Cumulative));
        return options;
    });

    protected bool HasNewcomers => Dynamics.Newcomers.Count > 0;

    protected const string JoinedBeforeHistoryHint = "Joined before the loaded history begins";

    /// <summary>"Never" is known only from a whole history that holds the join: past the end of a period, or before the
    /// loaded history, the newcomer may well have written.</summary>
    protected string NoFirstMessageText(NewcomerRow newcomer) => !ShownPeriod.IsAllTime ? $"none {ShownPeriod.InPeriod}"
        : newcomer.JoinedBeforeHistory ? Placeholder.Missing
        : "never spoke";

    protected IReadOnlyList<NewcomerRow> Newcomers => GetOrCompute(nameof(Newcomers), () =>
        (IReadOnlyList<NewcomerRow>)Dynamics.Newcomers
            .OrderByDescending(newcomer => newcomer.JoinDate)
            .ThenBy(newcomer => newcomer.UserId, StringComparer.Ordinal)
            .Select((newcomer, index) => new NewcomerRow(
                Sequence: index + 1,
                UserId: newcomer.UserId,
                Name: ResolveMemberOrRosterName(newcomer.UserId),
                JoinDate: DayOf(newcomer.JoinDate),
                FirstMessage: newcomer.FirstMessageDate is { } first ? DayOf(first) : null,
                TimeToFirst: newcomer.TimeToFirstMessage is { } gap ? FormatGap(gap) : Placeholder.Missing,
                JoinedBeforeHistory: newcomer.JoinedBeforeHistory,
                GotReply: newcomer.FirstMessageGotReply,
                MessagesInWindow: newcomer.MessagesInFirstDays,
                SpokeUp: newcomer.FirstMessageDate is not null))
            .ToList());

    protected string NoNewcomersText => Dynamics.Founders.Count > 0
        ? $"No one is recorded joining{(ShownPeriod.IsAllTime ? "" : $" {ShownPeriod.InPeriod}")} after the group was created, so there are no newcomers to track."
        : $"No joins are recorded {ShownPeriod.InPeriodOr("for this group")}, so there are no newcomers to track.";

    /// <summary>Counts people, as the rows count joins; a join before the loaded history tells nothing of the first days.</summary>
    protected string NewcomerSummary
    {
        get
        {
            var counts = Dynamics.NewcomerCounts;
            if (counts.People == 0)
                return counts.JoinedBeforeHistory == 1
                    ? "The newcomer joined before the loaded history begins, so their first days are not in it."
                    : $"All {NumberFormat.Integer(counts.JoinedBeforeHistory)} newcomers joined before the loaded history begins, so their first days are not in it.";

            return PostedClause(counts) + BeforeHistoryClause(counts.JoinedBeforeHistory);
        }
    }

    private string PostedClause(NewcomerCounts counts)
    {
        int people = counts.People;
        int posted = counts.Posted;
        if (posted == 0)
            return (ShownPeriod.IsAllTime, people == 1) switch
            {
                (true, true) => "The newcomer has not posted yet.",
                (true, false) => $"None of the {NumberFormat.Integer(people)} newcomers has posted yet.",
                (false, true) => $"The newcomer posted nothing {ShownPeriod.InPeriod}.",
                (false, false) => $"None of the {NumberFormat.Integer(people)} newcomers posted {ShownPeriod.InPeriod}.",
            };

        var postedText = posted == people
            ? people == 1 ? "The newcomer has posted" : $"All {NumberFormat.Integer(people)} newcomers have posted"
            : $"{NumberFormat.Integer(posted)} of {NumberFormat.Integer(people)} newcomers {(posted == 1 ? "has" : "have")} posted";
        if (!TellsReplies)
            return $"{postedText}.";
        if (posted == 1)
            return $"{postedText} {(counts.GotReply == 1 ? "and got a reply" : "but got no reply")} to their first message.";

        var replied = counts.GotReply == 0 ? "none" : NumberFormat.Integer(counts.GotReply);
        return $"{postedText}; {replied} got a reply to their first message.";
    }

    private static string BeforeHistoryClause(int joinedBeforeHistory) => joinedBeforeHistory == 0
        ? string.Empty
        : $" {NumberFormat.Integer(joinedBeforeHistory)} more joined before the loaded history begins, so their first days are not in it.";

    private bool HasLeft(string userId) => RosterMemberIds.Count > 0 && !RosterMemberIds.Contains(userId);

    protected IReadOnlyList<RecencyRow> QuietMembers => GetOrCompute(nameof(QuietMembers), () =>
        (IReadOnlyList<RecencyRow>)Dynamics.ActivityRecency
            .Select(recency => new RecencyRow(
                recency.UserId, ResolveUserName(recency.UserId), DayOf(recency.LastMessageDate),
                recency.DaysQuiet, recency.Recency, HasLeft(recency.UserId)))
            .Where(row => row.Recency != RecencyClass.Active || row.HasLeft)
            .OrderByDescending(row => row.DaysQuiet)
            .ThenBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList());

    protected bool HasQuietMembers => QuietMembers.Count > 0;

    protected string? QuietDaysCountedTo => QuietCountedTo is { } countedTo ? $"Counted up to {countedTo}." : null;

    protected string EveryoneActiveText => QuietCountedTo is { } countedTo
        ? $"As of {countedTo}, everyone who posted is still active — nobody has faded or gone dormant."
        : "Everyone who posted is still active — nobody has faded or gone dormant.";

    // Quiet days count to the group's own last message, not today; a group that wrote today needs no note.
    private string? QuietCountedTo
    {
        get
        {
            if (Dynamics.LastMessageDay is not { } lastDay || DateOnly.FromDateTime(lastDay) == ShownPeriod.Today)
                return null;

            var lastMessage = ShownPeriod.IsAllTime ? "the group's last message" : $"the group's last message {ShownPeriod.InPeriod}";
            return $"{lastMessage}, {DateFormat.Day(lastDay)}";
        }
    }

    protected int SilentCount => SilentRosterMembers.Count;

    private int LeftAuthorsCount => Dynamics.ActivityRecency.Count(recency => HasLeft(recency.UserId));

    protected IReadOnlyList<RecencySlice> RecencySlices => GetOrCompute(nameof(RecencySlices), () =>
    {
        int CountOf(RecencyClass recency) =>
            Dynamics.ActivityRecency.Count(member => member.Recency == recency && !HasLeft(member.UserId));

        return (IReadOnlyList<RecencySlice>)(new List<RecencySlice>
        {
            new(RecencyStyle.Label(RecencyClass.Active), CountOf(RecencyClass.Active), RecencyStyle.ActiveColor),
            new(RecencyStyle.Label(RecencyClass.Fading), CountOf(RecencyClass.Fading), RecencyStyle.FadingColor),
            new(RecencyStyle.Label(RecencyClass.Dormant), CountOf(RecencyClass.Dormant), RecencyStyle.DormantColor),
            new(RecencyStyle.LeftLabel, LeftAuthorsCount, RecencyStyle.LeftColor),
            new("Silent", SilentCount, SilentColor),
        })
            .Where(slice => slice.Count > 0)
            .ToList();
    });

    /// <summary>The members who wrote and the silent ones make the group; the authors who left join them only as people.</summary>
    protected string RecencyTotalLabel => (SilentCount > 0, LeftAuthorsCount > 0) switch
    {
        (false, _) => "Authors",
        (true, false) => "Members",
        (true, true) => "People",
    };

    protected ApexChartOptions<RecencySlice> RecencyChartOptions => GetOrCompute(nameof(RecencyChartOptions), () =>
    {
        var options = CreateCircularChartOptions<RecencySlice>(
            colors: RecencySlices.Select(slice => slice.Color).ToList(), donutTotalLabel: RecencyTotalLabel);
        options.PlotOptions.Pie.DataLabels = new PieDataLabels { MinAngleToShowLabel = FullTurnDegrees * SmallestLabeledSliceShare };
        return options;
    });
}
