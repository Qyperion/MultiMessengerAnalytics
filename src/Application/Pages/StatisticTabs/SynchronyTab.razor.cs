using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class SynchronyTabComponent : StatisticsTabBase
{
    [CascadingParameter(Name = CascadeNames.HighlightedMemberId)]
    public string? HighlightedMemberId { get; set; }

    protected IReadOnlyList<HourlyActivitySeries> HourlyActivityOverlay =>
        GetOrCompute($"{nameof(HourlyActivityOverlay)}:{HighlightedMemberId}", BuildHourlyActivityOverlay);

    protected bool HasData => Statistics.ActivitySynchrony.ByHour.Count > 0
                              && Statistics.ActivitySynchrony.TopActiveHoursByUser.Count > 0;

    /// <summary>A group shows the mean pairwise overlap: the all-member one collapses toward 0.</summary>
    private double DisplaySyncScore =>
        IsGroup ? Statistics.ActivitySynchrony.MeanPairwiseSyncScore : Statistics.ActivitySynchrony.OverallSyncScore;

    protected double SyncScorePercent => Math.Round(DisplaySyncScore * 100, 2, MidpointRounding.ToEven);

    protected IReadOnlyList<HeadlineFigure> HeadlineFigures => GetOrCompute(nameof(HeadlineFigures), () =>
        IsGroup ? BuildGroupFigures() : BuildPrivateFigures());

    private IReadOnlyList<HeadlineFigure> BuildPrivateFigures()
    {
        var synchrony = Statistics.ActivitySynchrony;
        var figures = new List<HeadlineFigure>();
        foreach (var user in UsersStatistics)
        {
            if (synchrony.TopActiveHoursByUser.TryGetValue(ResolveMemberId(user), out var hours) && hours.Count > 0)
                figures.Add(new HeadlineFigure($"Busiest hour · {ResolveMemberName(user)}", HourRange.Of(hours[0]), FollowingHours(hours)));
        }

        if (synchrony.MostSharedHour is { } shared)
        {
            figures.Add(new HeadlineFigure(
                "Most shared hour",
                HourRange.Of(shared.Hour),
                $"each sends at least {NumberFormat.Percent(shared.OverlapScore)} of their messages then"));
        }

        return figures;
    }

    // A group's all-member overlap collapses toward zero, so it shows where the top members' peaks fall instead.
    private IReadOnlyList<HeadlineFigure> BuildGroupFigures()
    {
        var hourly = AllUsersStatistics.DateStatistics.GroupedByHours;
        if (hourly.Count == 0 || hourly.All(hour => hour.MessagesCount == 0))
            return [];

        int busiestHour = hourly.OrderByDescending(hour => hour.MessagesCount).ThenBy(hour => hour.Hour).First().Hour;
        var figures = new List<HeadlineFigure> { new("Busiest hour", HourRange.Of(busiestHour), "for the group as a whole") };

        var peaks = new List<(string Name, int Hour)>();
        foreach (var member in TopMembersByMessages())
        {
            if (Statistics.ActivitySynchrony.TopActiveHoursByUser.TryGetValue(ResolveMemberId(member), out var hours) && hours.Count > 0)
                peaks.Add((ResolveMemberName(member), hours[0]));
        }

        if (peaks.Count == 0)
            return figures;

        string? NamesPeakingAt(int hour) =>
            peaks.Any(peak => peak.Hour == hour) ? string.Join(", ", peaks.Where(peak => peak.Hour == hour).Select(peak => peak.Name)) : null;

        int dayStart = Statistics.Configuration.DayBoundary.StartHour;
        int HourOfDay(int hour) => (hour - dayStart + 24) % 24;
        int earliest = peaks.MinBy(peak => HourOfDay(peak.Hour)).Hour;
        int latest = peaks.MaxBy(peak => HourOfDay(peak.Hour)).Hour;
        bool topMembersOnly = peaks.Count < UsersStatistics.Count;

        // With every peak in one hour, the earliest, the latest and those peaking at the busiest hour are one list.
        if (earliest == latest)
        {
            string whose = topMembersOnly ? $"Peak of the {NumberFormat.Integer(peaks.Count)} busiest" : "Peak of every member";
            figures.Add(new HeadlineFigure(whose, HourRange.Of(earliest), NamesPeakingAt(earliest)));
            return figures;
        }

        figures.Add(new HeadlineFigure(
            "Members peaking then",
            $"{NumberFormat.Integer(peaks.Count(peak => peak.Hour == busiestHour))} of {(topMembersOnly ? "the " : string.Empty)}{NumberFormat.Integer(peaks.Count)}{(topMembersOnly ? " busiest" : string.Empty)}",
            NamesPeakingAt(busiestHour)));
        figures.Add(new HeadlineFigure("Earliest peak", HourRange.Of(earliest), NamesPeakingAt(earliest)));
        figures.Add(new HeadlineFigure("Latest peak", HourRange.Of(latest), NamesPeakingAt(latest)));
        return figures;
    }

    private static string? FollowingHours(IReadOnlyList<int> hours) =>
        hours.Count > 1 ? $"then {TextList.JoinWithAnd([.. hours.Skip(1).Select(HourRange.Of)])}" : null;

    protected HourlyActivityViewMode SelectedViewMode
    {
        get => CardView(HourlyActivityViewMode.Overlay);
        set => KeepCardView(value);
    }

    protected ApexChartOptions<HourlyActivityPoint> OverlayOptions =>
        GetOrCompute($"{nameof(OverlayOptions)}:{HighlightedMemberId}", () => BuildOverlayOptions(HourlyActivityOverlay, IsGroup));

    protected string? OverlayNote => GetOrCompute($"{nameof(OverlayNote)}:{HighlightedMemberId}", BuildOverlayNote);

    protected HourClock HourClock => GetOrCompute($"{nameof(HourClock)}:{HighlightedMemberId}", BuildHourClock);

    protected string PolarNote => IsGroup
        ? $"{OverlayNote} The bars are all members together and each line is one member, all in shares of their own messages."
        : PrivateUnitNote;

    private string PrivateUnitNote => $"Each {(IsPairOfGroupMembers ? "member" : "person")}'s share of their own messages per hour of day.";

    private const double PrivateFillOpacity = 0.35;

    // The group's curve keeps a visible fill; the members' stay faint so six overlapping areas don't turn muddy.
    private const double GroupFillOpacity = 0.18;
    private const double MemberFillOpacity = 0.06;
    private const double PickedMemberFillOpacity = 0.12;

    private const double LineWidthPx = 2;
    private const double PickedLineWidthPx = 4;
    private const double MarkerSizePx = 3;

    private static string MessagesText(int messages) => NumberFormat.Quantity(messages, "message");

    private static ApexChartOptions<HourlyActivityPoint> BuildOverlayOptions(
        IReadOnlyList<HourlyActivitySeries> series, bool solidFill)
    {
        var options = CreateChartOptions<HourlyActivityPoint>(
            [.. series.Select(line => line.Color)],
            yAxisTitle: "Share of own messages",
            xAxisTitle: "Hour");
        options.Fill = new Fill { Opacity = series.Select(line => line.FillOpacity).ToList() };
        options.Stroke = new Stroke { Curve = Curve.Straight, Width = series.Select(line => line.LineWidthPx).ToList() };
        options.Markers = new Markers { Size = MarkerSizePx };
        UsePercentAxisAndTooltip(options);
        WithPointNotesInTooltip(options, [.. series.Select(line => (IReadOnlyList<string?>)[.. line.Points.Select(point => MessagesText(point.Messages))])]);

        // An area's default gradient ignores the opacities, and a group's six gradients stack into one dense band.
        if (solidFill)
            options.Fill.Type = FillType.Solid;

        return options;
    }

    // Every line is the share of its own messages per hour: a group's counts dwarf any member's, and the card's
    // two views stay in one unit.
    private List<HourlyActivitySeries> BuildHourlyActivityOverlay()
    {
        if (!IsGroup)
        {
            return
            [
                .. UsersStatistics.Select(user => new HourlyActivitySeries(
                    ResolveMemberName(user),
                    ColorOfMember(ResolveMemberId(user)),
                    HourlyPoints(user),
                    PrivateFillOpacity,
                    LineWidthPx)),
            ];
        }

        var (busiest, picked) = GroupOverlayMembers();
        List<UserMessagesStatistics> members = picked is null || busiest.Contains(picked) ? [.. busiest] : [.. busiest, picked];
        var colors = UserColorsPalette.ShownMemberColors(
            GetUserColorMap(), [.. members.Select(member => (string?)ResolveMemberId(member))]);

        var series = new List<HourlyActivitySeries>(members.Count + 1)
        {
            new(MemberDisplayName.OfScope(AllUsersStatistics), UserColorsPalette.Aggregate, HourlyPoints(AllUsersStatistics), GroupFillOpacity, LineWidthPx),
        };
        for (int i = 0; i < members.Count; i++)
        {
            bool isPicked = members[i] == picked;
            series.Add(new HourlyActivitySeries(
                ResolveMemberName(members[i]),
                colors[i],
                HourlyPoints(members[i]),
                isPicked ? PickedMemberFillOpacity : MemberFillOpacity,
                isPicked ? PickedLineWidthPx : LineWidthPx,
                isPicked));
        }

        return series;
    }

    // The polar view draws the overlay's own series: a group's whole as bars under its members' lines.
    private HourClock BuildHourClock()
    {
        var series = HourlyActivityOverlay;
        if (!IsGroup)
        {
            return new HourClock(
                [.. UsersStatistics.Select(user => new HourClockSeries(
                    ResolveMemberName(user), ColorOfMember(ResolveMemberId(user)), HourClock.SharesOf(user.DateStatistics),
                    Messages: HourClock.MessagesOf(user.DateStatistics)))],
                Lines: []);
        }

        return new HourClock(
            [ClockSeriesOf(series[0])],
            [.. series.Skip(1).Select(ClockSeriesOf)]);

        static HourClockSeries ClockSeriesOf(HourlyActivitySeries line) => new(
            line.Name, line.Color, [.. line.Points.Select(point => point.Value)], line.IsPicked, [.. line.Points.Select(point => point.Messages)]);
    }

    private (IReadOnlyList<UserMessagesStatistics> Busiest, UserMessagesStatistics? Picked) GroupOverlayMembers()
    {
        var busiest = TopMembersByMessages(GroupPresentationContext.OverlayTopK).Where(HasMessages).ToList();
        var picked = HighlightedMemberId is { Length: > 0 } pickedId
            ? UsersStatistics.FirstOrDefault(user => HasMessages(user) && ResolveMemberId(user) == pickedId)
            : null;
        return (busiest, picked);
    }

    private static bool HasMessages(UserMessagesStatistics user) => user.CountStatistics.MessagesCount > 0;

    private string? BuildOverlayNote()
    {
        if (!IsGroup)
            return PrivateUnitNote;

        var (busiest, picked) = GroupOverlayMembers();
        bool drawsEveryMember = UsersStatistics.Count(HasMessages) <= busiest.Count;
        string lines = drawsEveryMember ? "All members together and each one on their own" : $"All members and the {NumberFormat.InWords(GroupPresentationContext.OverlayTopK)} busiest";

        if (picked is null)
            return drawsEveryMember ? $"{lines}." : $"{lines}; pick a member in Find member above to add them.";

        string name = ResolveMemberName(picked);
        return busiest.Contains(picked)
            ? $"{lines}; the bold line is {name}, picked in Find member."
            : $"{lines}, plus {name} picked in Find member.";
    }

    private static List<HourlyActivityPoint> HourlyPoints(UserMessagesStatistics scope)
    {
        var messages = HourClock.MessagesOf(scope.DateStatistics);
        return
        [
            .. HourClock.SharesOf(scope.DateStatistics).Select((share, hour) => new HourlyActivityPoint(ClockFormat.HourOfDay(hour), share, messages[hour])),
        ];
    }
}

public enum HourlyActivityViewMode
{
    Overlay,
    Polar,
}

/// <param name="Value">A percent of the series' own messages.</param>
/// <param name="Messages">The messages behind the percent, which the tooltip names.</param>
public sealed record HourlyActivityPoint(string Hour, double Value, int Messages);

/// <param name="IsPicked">The member picked in Find member: drawn bold.</param>
public sealed record HourlyActivitySeries(
    string Name, string Color, IReadOnlyList<HourlyActivityPoint> Points, double FillOpacity, double LineWidthPx, bool IsPicked = false);
