using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class VolumeTrendsTabComponent : StatisticsTabBase
{
    // A step kept from a shorter period can be too dense for this one.
    protected ActivityChartGrouping SelectedGrouping
    {
        get => CardView(StartingGrouping) is var kept && !IsGroupingDisabled(kept) ? kept : StartingGrouping;
        set
        {
            KeepCardView(value);
            ApplyPeriodLabels();
        }
    }

    /// <summary>The step the other trend tabs open on, or the first coarser one that is not too dense.</summary>
    private ActivityChartGrouping StartingGrouping => GetOrCompute(nameof(StartingGrouping), () =>
    {
        var suited = ToActivityGrouping(TrendViz.StartingGrouping(Trends.Summaries));
        return Enum.GetValues<ActivityChartGrouping>().Where(grouping => grouping >= suited).FirstOrDefault(grouping => !IsGroupingDisabled(grouping), suited);
    });

    /// <summary>The periods of one line: used to disable granularities that would crash ApexCharts.</summary>
    protected int PointCount(ActivityChartGrouping grouping) => MessagesOverTime(grouping).FirstOrDefault()?.Points.Count ?? 0;

    protected bool IsGroupingDisabled(ActivityChartGrouping grouping)
    {
        int points = PointCount(grouping);
        return points > StatisticsDisplayConstants.Activity.MaxChartPoints
            || points * DrawnLineCount > StatisticsDisplayConstants.Activity.MaxChartPointsAcrossLines;
    }

    protected static readonly string DisabledGroupingsHint =
        $"A step is unavailable when a chart would draw more than {NumberFormat.Integer(StatisticsDisplayConstants.Activity.MaxChartPoints)} "
        + $"points on a line or {NumberFormat.Integer(StatisticsDisplayConstants.Activity.MaxChartPointsAcrossLines)} across all its lines: "
        + "a chart that dense renders very slowly and can crash.";

    // Each chart draws the same members whatever the step, so the lines are counted on the coarsest.
    private int DrawnLineCount =>
        GetOrCompute(nameof(DrawnLineCount), () => SelectDisplaySeries(MessagesSeriesOf(ActivityChartGrouping.Year)).Count);

    protected IReadOnlyList<ChartSeries> MessagesSeries => MessagesSeriesOf(SelectedGrouping);

    private IReadOnlyList<ChartSeries> MessagesSeriesOf(ActivityChartGrouping grouping) =>
        GetOrCompute($"{nameof(MessagesSeries)}:{grouping}", () =>
            MessagesOverTime(grouping).Select(series => series.ToChartSeries(grouping)).ToList());

    protected IReadOnlyList<ChartSeries> CharsSeries =>
        GetOrCompute($"{nameof(CharsSeries)}:{SelectedGrouping}", () =>
            CharactersOverTime(SelectedGrouping).Select(series => series.ToChartSeries(SelectedGrouping)).ToList());

    protected IReadOnlyList<ChartSeries> CumulativeSeries =>
        GetOrCompute($"{nameof(CumulativeSeries)}:{SelectedGrouping}", () => MessagesSeries.Select(ToCumulativeSeries).ToList());

    // A group's tail is left out: its volume stays in the "All" line.
    protected IReadOnlyList<ChartSeries> DisplayMessagesSeries =>
        GetOrCompute($"{nameof(DisplayMessagesSeries)}:{SelectedGrouping}", () => SelectDisplaySeries(MessagesSeries));

    protected IReadOnlyList<ChartSeries> DisplayCharsSeries =>
        GetOrCompute($"{nameof(DisplayCharsSeries)}:{SelectedGrouping}", () => SelectDisplaySeries(CharsSeries));

    protected IReadOnlyList<ChartSeries> DisplayCumulativeSeries =>
        GetOrCompute($"{nameof(DisplayCumulativeSeries)}:{SelectedGrouping}", () => SelectDisplaySeries(CumulativeSeries));

    private IReadOnlyList<ChartSeries> SelectDisplaySeries(IReadOnlyList<ChartSeries> series)
    {
        if (IsGroup)
            return SelectGroupSeries(series, s => s.UserId).Select(item => item.Series).ToList();
        return HasOneParticipant ? series.Where(s => !string.IsNullOrEmpty(s.UserId)).ToList() : series;
    }

    /// <summary>In a group the total and the leader would set the scale and leave everyone else lying on the axis, so
    /// the total is drawn as columns on an axis of its own. A private chat keeps three lines: its total is the sum of
    /// two and flattens neither.</summary>
    protected SeriesType SeriesTypeOf(IReadOnlyList<ChartSeries> shown, ChartSeries series) =>
        ShowsTotalAsColumns(shown) && ReferenceEquals(series, shown[0]) ? SeriesType.Bar : SeriesType.Line;

    private bool ShowsTotalAsColumns(IReadOnlyList<ChartSeries> shown) =>
        IsGroup && shown.Count > 1 && string.IsNullOrEmpty(shown[0].UserId);

    private void ShowTotalAsColumns(
        ApexChartOptions<ChartPoint> options, IReadOnlyList<ChartSeries> shown, string membersAxisTitle, string totalAxisTitle,
        bool joinColumns = false)
    {
        if (!ShowsTotalAsColumns(shown))
            return;

        UseTotalColumnsUnderLines(
            options,
            shown[0].DisplayName,
            [.. shown.Skip(1).Select(series => series.DisplayName)],
            membersAxisTitle,
            totalAxisTitle,
            highestLineValue: (double)shown.Skip(1).SelectMany(series => series.Points).Select(point => point.Y).DefaultIfEmpty().Max(),
            highestTotal: (double)shown[0].Points.Select(point => point.Y).DefaultIfEmpty().Max(),
            joinColumns);
    }

    public enum MessagesPerPeriodView
    {
        Volume,
        Ranks,
    }

    protected MessagesPerPeriodView MessagesView
    {
        get => CardView(MessagesPerPeriodView.Volume);
        set => KeepCardView(value);
    }

    protected bool ShowsRanks => IsGroup && MessagesView == MessagesPerPeriodView.Ranks;

    protected const int LowVolumeThreshold = StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold;

    /// <summary>The group's messages per period, then the shown members' in their colors.</summary>
    private sealed record ShownMessages(
        IReadOnlyList<string> Periods, IReadOnlyList<decimal> Group, IReadOnlyList<PeriodMessages> Members);

    private static readonly ShownMessages NoShownMessages = new([], [], []);

    private ShownMessages MessagesOfShownMembers => GetOrCompute($"{nameof(MessagesOfShownMembers)}:{SelectedGrouping}", () =>
    {
        var shown = SelectGroupSeries(MessagesSeries, series => series.UserId);
        if (shown.FirstOrDefault(item => string.IsNullOrEmpty(item.Series.UserId)) is not { } group)
            return NoShownMessages;

        return new ShownMessages(
            [.. group.Series.Points.Select(point => point.X)],
            [.. group.Series.Points.Select(point => point.Y)],
            [
                .. shown.Where(item => !string.IsNullOrEmpty(item.Series.UserId)).Select(item => new PeriodMessages(
                    item.Series.DisplayName, item.Color, [.. item.Series.Points.Select(point => point.Y)])),
            ]);
    });

    protected PeriodRanks PeriodRanks => GetOrCompute($"{nameof(PeriodRanks)}:{SelectedGrouping}", () =>
    {
        var shown = MessagesOfShownMembers;
        return PeriodRanks.Of(shown.Periods, shown.Group, shown.Members, LowVolumeThreshold);
    });

    private const string WholeGroup = "the whole group";

    protected string? RanksUnavailableText => PeriodRanksReading.Unavailable(PeriodRanks, WholeGroup);

    public enum CumulativeMessagesView
    {
        Lines,
        Race,
    }

    protected CumulativeMessagesView CumulativeView
    {
        get => CardView(CumulativeMessagesView.Lines);
        set => KeepCardView(value);
    }

    protected bool ShowsRace => IsGroup && CumulativeView == CumulativeMessagesView.Race;

    protected MemberRace MemberRace => GetOrCompute($"{nameof(MemberRace)}:{SelectedGrouping}", () =>
    {
        var shown = MessagesOfShownMembers;
        return MemberRace.Of(shown.Periods, shown.Group, shown.Members, LowVolumeThreshold);
    });

    protected const string NoRaceText =
        "The whole history falls into one period, so there is nothing to play. Choose a finer granularity above.";

    protected string RaceReading
    {
        get
        {
            string reading =
                $"The {NumberFormat.Integer(MemberRace.Runners.Count)} shown members by messages sent so far, period by period. It "
                + "opens on the totals of the whole history; Play runs it from the first period, and the slider jumps to any period.";
            return MemberRace.EndsWithQuietTail
                ? $"{reading} The quiet stretch after {MemberRace.Steps[^2]} — no period with {NumberFormat.Integer(LowVolumeThreshold)} "
                  + "messages or more — is the one last step."
                : reading;
        }
    }

    protected string RanksReading => PeriodRanksReading.Of(PeriodRanks,
        $"Each line is a member's place among the {NumberFormat.Integer(PeriodRanks.Depth)} shown, by messages in the period: "
        + "#1 wrote the most. A line breaks where the member wrote nothing.",
        WholeGroup, "the members");

    public VolumeTrendsTabComponent()
    {
        string cursorGroup = NewCursorGroup();
        ShareCursor(MessagesOptions, cursorGroup);
        ShareCursor(CharsOptions, cursorGroup);
        ShareCursor(CumulativeOptions, cursorGroup);
    }

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        ApplySeriesColors();
        ApplyPeriodLabels();
    }

    // The charts are keyed by the grouping, so they re-mount and pick these up. A running total does not drop in a
    // partial period, so the cumulative chart marks none.
    private void ApplyPeriodLabels()
    {
        int pointCount = PointCount(SelectedGrouping);
        UseSparsePeriodLabels(MessagesOptions, pointCount, SelectedGrouping);
        UseSparsePeriodLabels(CharsOptions, pointCount, SelectedGrouping);
        UseSparsePeriodLabels(CumulativeOptions, pointCount, SelectedGrouping);
        UseSparsePeriodLabels(AuthorsOptions, AuthorsSeries.Count, SelectedGrouping);

        ShowTotalAsColumns(MessagesOptions, DisplayMessagesSeries, "Messages per member", "All messages");
        ShowTotalAsColumns(CharsOptions, DisplayCharsSeries, "Characters per member", "All characters");
        ShowTotalAsColumns(CumulativeOptions, DisplayCumulativeSeries, "Cumulative messages per member", "All cumulative messages", joinColumns: true);

        var marks = VolumePartialPeriods;
        MarkPartialPeriods(MessagesOptions, marks);
        MarkPeak(
            MessagesOptions, MessagesPeak, pointCount,
            yAxisIndex: ShowsTotalAsColumns(DisplayMessagesSeries) ? TotalColumnsAxisIndex : 0);
        MarkPartialPeriods(CharsOptions, marks);
        MarkPartialPeriods(AuthorsOptions, AuthorsPartialPeriods);
    }

    protected PartialPeriodMarks VolumePartialPeriods => GetOrCompute($"{nameof(VolumePartialPeriods)}:{SelectedGrouping}", () =>
        PartialPeriodMarks.Of(
            MessagesOverTime(SelectedGrouping).FirstOrDefault()?.Points.Select(point => point.PeriodStart) ?? [], SelectedGrouping, CoveredDays));

    protected PartialPeriodMarks AuthorsPartialPeriods => GetOrCompute($"{nameof(AuthorsPartialPeriods)}:{SelectedGrouping}", () =>
        PartialPeriodMarks.Of(AuthorsPoints.Select(point => point.PeriodStart), SelectedGrouping, CoveredDays));

    /// <summary>Of the whole conversation, which the chart draws as its first series: with one participant, theirs.</summary>
    protected PeriodPeak? MessagesPeak =>
        DisplayMessagesSeries.FirstOrDefault() is { } all && (string.IsNullOrEmpty(all.UserId) || HasOneParticipant)
            ? PeriodPeak.Of([.. all.Points.Select(point => point.X)], [.. all.Points.Select(point => point.Y)])
            : null;

    // Set here, not in the display-series getters: those must not mutate chart options on every render.
    private void ApplySeriesColors()
    {
        MessagesOptions.Colors = ColorsOfSeries(MessagesSeries);
        CharsOptions.Colors = ColorsOfSeries(CharsSeries);
        CumulativeOptions.Colors = ColorsOfSeries(CumulativeSeries);
    }

    private List<string> ColorsOfSeries(IReadOnlyList<ChartSeries> series)
    {
        if (!IsGroup)
            return HasOneParticipant ? [.. SeriesColors] : [UserColorsPalette.Aggregate, .. SeriesColors];

        return SelectGroupSeries(series, s => s.UserId)
            .Select(item => string.IsNullOrEmpty(item.Series.UserId) ? UserColorsPalette.AggregateColumns : item.Color)
            .ToList();
    }

    protected readonly ApexChartOptions<ChartPoint> MessagesOptions = CountOptions("Messages");

    protected readonly ApexChartOptions<ChartPoint> CharsOptions = CountOptions("Characters");

    protected readonly ApexChartOptions<ChartPoint> CumulativeOptions = CountOptions("Cumulative messages");

    private static ApexChartOptions<ChartPoint> CountOptions(string yAxisTitle, string[]? colors = null) =>
        StartValueAxisAtZero(TrendViz.ApplyPrecision(CreateChartOptions<ChartPoint>(colors, yAxisTitle: yAxisTitle, xAxisTitle: "Period"), 0));

    private static ChartSeries ToCumulativeSeries(ChartSeries source)
    {
        var points = new List<ChartPoint>(source.Points.Count);
        decimal running = 0;
        foreach (var point in source.Points)
        {
            running += point.Y;
            points.Add(new ChartPoint { X = point.X, Y = running });
        }
        // Without the UserId the top-K selection would take every cumulative series for the aggregate.
        return new ChartSeries(source.SeriesName, source.UserId, points);
    }

    protected ActiveAuthorsTimeline ActiveAuthors => Statistics.ActiveAuthors;

    protected IReadOnlyList<ActiveAuthorsPoint> AuthorsPoints =>
        GetOrCompute($"{nameof(AuthorsPoints)}:{SelectedGrouping}", () =>
            ShownPeriod.StepsOf(ActiveAuthors.PointsByGrouping[SelectedGrouping], point => point.PeriodStart));

    protected IReadOnlyList<ChartPoint> AuthorsSeries =>
        GetOrCompute($"{nameof(AuthorsSeries)}:{SelectedGrouping}", () =>
            AuthorsPoints.Select(point => new ChartPoint { X = PeriodLabel.Format(point.PeriodStart, SelectedGrouping), Y = point.DistinctAuthors }).ToList());

    protected ActiveAuthorsPoint? AuthorsPeak => ActiveAuthorsTimeline.PeakOf(AuthorsPoints);

    protected bool HasAuthorsPeak => AuthorsPeak is not null;

    protected string PeakLivelinessValue =>
        AuthorsPeak is { } peak ? NumberFormat.Integer(peak.DistinctAuthors) : Placeholder.Missing;

    protected string PeakLivelinessCaption => AuthorsPeak is { } peak
        ? $"active members · {PeriodLabel.Format(peak.PeriodStart, SelectedGrouping)} · {NumberFormat.Quantity(peak.MessagesCount, "message")}"
        : string.Empty;

    protected readonly ApexChartOptions<ChartPoint> AuthorsOptions = CountOptions("Active members", colors: [UserColorsPalette.Primary]);
}
