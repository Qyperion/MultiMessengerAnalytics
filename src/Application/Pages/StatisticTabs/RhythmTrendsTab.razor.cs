using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;

using System.Globalization;
using System.Text.Json;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class RhythmTrendsTabComponent : PeriodTrendsTabBase
{
    protected SessionTrendMetric SelectedSessionMetric
    {
        get => CardView(SessionTrendMetric.MedianMessagesPerSession);
        set => KeepCardView(value);
    }

    protected bool HasSessions => Trends.SessionTrends[SelectedGrouping].Count > 0;

    // A median leaves out every period of fewer sessions than it needs, so a chat of rare sessions may have none to draw;
    // one alone would be a lone dot between empty axes.
    protected bool HasSessionShape => SessionShapePeriods.Count >= MinSessionShapePeriods;

    private const int MinSessionShapePeriods = 2;

    private IReadOnlyList<string> SessionShapePeriods =>
        [.. SessionMetricPoints.Where(point => point.Value is not null).Select(point => point.Period)];

    protected string? SparsePeriodsNote => TrendViz.IsMedian(SelectedSessionMetric)
        ? $"Hidden for periods with fewer than {StatisticsConstants.Trends.MinSessionsForPeriodMedian} sessions."
        : null;

    protected string NoSessionShapeText
    {
        get
        {
            string periods = SessionShapePeriods is [var only] ? $"Only {only}" : $"No {PeriodNoun}";
            return $"{periods} has {ShapedSessions}, so there is no session shape to draw.";
        }
    }

    // The chat's first session has no gap before it, so its period may have sessions enough and still no median gap.
    private string ShapedSessions => SelectedSessionMetric switch
    {
        SessionTrendMetric.MedianGapBeforeHours => $"{StatisticsConstants.Trends.MinSessionsForPeriodMedian} or more sessions after an earlier one",
        _ when TrendViz.IsMedian(SelectedSessionMetric) => $"{StatisticsConstants.Trends.MinSessionsForPeriodMedian} or more sessions",
        _ => "sessions",
    };

    protected IReadOnlyList<TrendChartPoint> SessionCountPoints => GetOrCompute($"{nameof(SessionCountPoints)}:{SelectedGrouping}", () =>
        Trends.SessionTrends[SelectedGrouping].Select(period => new TrendChartPoint(LabelOf(period.PeriodStart), period.SessionsCount)).ToList());

    protected IReadOnlyList<TrendChartPoint> SessionMetricPoints =>
        GetOrCompute($"{nameof(SessionMetricPoints)}:{SelectedGrouping}:{SelectedSessionMetric}", () =>
            Trends.SessionTrends[SelectedGrouping].Select(period => new TrendChartPoint(LabelOf(period.PeriodStart), TrendViz.SelectSessionMetric(period, SelectedSessionMetric))).ToList());

    protected IReadOnlyList<NamedTrendSeries> SessionStarterSeries => GetOrCompute($"{nameof(SessionStarterSeries)}:{SelectedGrouping}", () =>
        BuildMemberSeries(
            Trends.SessionTrends[SelectedGrouping].Select(period => (period.PeriodStart, (IReadOnlyDictionary<string, int>?)period.StarterCountByUserId)),
            counts => counts.Sum()));

    // With one participant every session is theirs, and the chart would repeat the sessions per period.
    protected bool HasSeveralStarters => SessionStarterSeries.Count > 1;

    /// <summary>Stands in for the sessions per period, so each column's tooltip names its sum.</summary>
    protected ApexChartOptions<TrendChartPoint> SessionStarterOptions => GetOrCompute($"{nameof(SessionStarterOptions)}:{SelectedGrouping}", () =>
        WithColumnCursor(WithPeriodTotalsInTooltip(
            UseWholeNumberValueAxis(
                StackedOptions(SessionStarterSeries, "Sessions started", max100: false, SessionPartialPeriods),
                ColumnHeights(SessionStarterSeries)),
            SessionTotalsByLabel)));

    private IReadOnlyDictionary<string, string> SessionTotalsByLabel => Trends.SessionTrends[SelectedGrouping]
        .Where(period => period.SessionsCount > 0)
        .ToDictionary(period => LabelOf(period.PeriodStart), period => NumberFormat.Quantity(period.SessionsCount, "session"));

    // A stacked column stands as high as its series together, so the axis is sized by their sum.
    private static IEnumerable<double> ColumnHeights(IReadOnlyList<NamedTrendSeries> series) =>
        series.Count == 0
            ? []
            : Enumerable.Range(0, series[0].Points.Count).Select(index => series.Sum(item => (double)(item.Points[index].Value ?? 0m)));

    protected ApexChartOptions<TrendChartPoint> SessionMetricOptions =>
        GetOrCompute($"{nameof(SessionMetricOptions)}:{SelectedGrouping}:{SelectedSessionMetric}", () => WithLineCursor(FitValueAxisToFullPeriods(
            MarkPartialPeriods(
                WithIsolatedPointMarkers(
                    FadeLowVolume(
                        WithPeriodLabels(
                            StartValueAxisAtZero(TrendViz.ApplyPrecision(
                                CreateChartOptions<TrendChartPoint>(colors: [UserColorsPalette.Primary], yAxisTitle: TrendViz.SessionMetricLabel(SelectedSessionMetric), xAxisTitle: "Period"),
                                1,
                                percent: TrendViz.IsShare(SelectedSessionMetric))),
                            Trends.SessionTrends[SelectedGrouping].Count),
                        SessionPeriods),
                    SessionMetricPoints,
                    UserColorsPalette.Primary),
                SessionPartialPeriods),
            SessionPeriods,
            [SessionMetricPoints],
            value => TrendViz.ValueText(SelectedSessionMetric, value))));

    protected string? SessionAxisNote => GetOrCompute($"{nameof(SessionAxisNote)}:{SelectedGrouping}:{SelectedSessionMetric}", () =>
        FullPeriodsAxisCap(SessionPeriods, [SessionMetricPoints]) is { } cap
            ? FullPeriodsAxisNote(TrendViz.AxisTopText(SelectedSessionMetric, cap))
            : null);

    protected PartialPeriodMarks SessionPartialPeriods => GetOrCompute($"{nameof(SessionPartialPeriods)}:{SelectedGrouping}", () =>
        PartialPeriodsOf(Trends.SessionTrends[SelectedGrouping].Select(period => period.PeriodStart)));

    /// <summary>The strip under the session shape says it for the whole card.</summary>
    protected PartialPeriodMarks SessionsNoteMarks => HasSessionShape ? PartialPeriodMarks.None : SessionPartialPeriods;

    protected IReadOnlyList<PeriodVolume> SessionPeriods => GetOrCompute($"{nameof(SessionPeriods)}:{SelectedGrouping}", () =>
        (IReadOnlyList<PeriodVolume>)Trends.SessionTrends[SelectedGrouping]
            .Select(period => new PeriodVolume(LabelOf(period.PeriodStart), period.TotalMessages))
            .ToList());

    protected ApexChartOptions<TrendChartPoint> SessionCountOptions =>
        GetOrCompute($"{nameof(SessionCountOptions)}:{SelectedGrouping}", () => WithColumnCursor(MarkPartialPeriods(
            WithPeriodLabels(
                UseWholeNumberValueAxis(
                    TrendViz.ApplyPrecision(CreateChartOptions<TrendChartPoint>(colors: [SeriesColorsPalette.WholeConversation], yAxisTitle: "Sessions", xAxisTitle: "Period"), 0),
                    TrendViz.PlottedValues(SessionCountPoints)),
                Trends.SessionTrends[SelectedGrouping].Count),
            SessionPartialPeriods)));

    protected bool HasReplies => Trends.ReplyTrends[SelectedGrouping].Count > 0;

    protected bool HasReplyMedians => ReplyMedians.Count > 0;

    protected string NoReplyMediansText =>
        $"No {PeriodNoun} has {StatisticsConstants.Trends.MinRepliesForPeriodMedian} or more such replies, so there is no median to draw.";

    /// <summary>Shares the session charts' periods, so a period stands at the same x on every chart.</summary>
    private IReadOnlyList<DateTime> ReplyAxis =>
        GetOrCompute($"{nameof(ReplyAxis)}:{SelectedGrouping}", () =>
            (IReadOnlyList<DateTime>)Trends.SessionTrends[SelectedGrouping]
                .Select(period => period.PeriodStart)
                .Union(Trends.ReplyTrends[SelectedGrouping].Select(period => period.PeriodStart))
                .Order()
                .ToList());

    protected IReadOnlyList<TrendChartPoint> ReplyMedianPoints =>
        GetOrCompute($"{nameof(ReplyMedianPoints)}:{SelectedGrouping}", () =>
        {
            var medians = Trends.ReplyTrends[SelectedGrouping].ToDictionary(period => period.PeriodStart, period => period.MedianResponseMinutes);
            return ReplyAxis
                .Select(start => new TrendChartPoint(LabelOf(start), TrendViz.Round(medians.GetValueOrDefault(start), 1)))
                .ToList();
        });

    protected ApexChartOptions<TrendChartPoint> ReplyMedianOptions =>
        GetOrCompute($"{nameof(ReplyMedianOptions)}:{SelectedGrouping}", () =>
        {
            var options = WithPeriodLabels(
                TrendViz.ApplyPrecision(CreateChartOptions<TrendChartPoint>(colors: [UserColorsPalette.Primary], yAxisTitle: "Median response (min)", xAxisTitle: "Period"), 1),
                ReplyMedianPoints.Count);
            MarkPartialPeriods(WithIsolatedPointMarkers(options, ReplyMedianPoints, UserColorsPalette.Primary), ReplyPartialPeriods);
            if (ReplyAxisCap is { } cap)
                CapValueAxis(options, cap, ReplyMedians, minutes => $"{NumberFormat.UpToDecimals(minutes, cap.Decimals)} min");
            else
                UseRoundFractionalAxis(StartValueAxisAtZero(options), TrendViz.PlottedValues(ReplyMedianPoints));
            return WithLineCursor(options);
        });

    protected PartialPeriodMarks ReplyPartialPeriods => GetOrCompute($"{nameof(ReplyPartialPeriods)}:{SelectedGrouping}", () =>
        PartialPeriodsOf(ReplyAxis));

    /// <summary>Null unless one period's median is slow enough to flatten the others.</summary>
    private RoundValueAxis? ReplyAxisCap =>
        GetOrCompute($"{nameof(ReplyAxisCap)}:{SelectedGrouping}", () => ValueAxisMath.OutlierAxisCap(ReplyMedians.Select(median => median.Value)));

    protected string? ReplyAxisNote => ReplyAxisCap is { } cap
        ? $"The axis ends at {cap.TopText} min; ▲ marks a slower period with its value."
        : null;

    private List<(string Category, double Value)> ReplyMedians =>
        GetOrCompute($"{nameof(ReplyMedians)}:{SelectedGrouping}", () =>
        {
            var medians = new List<(string Category, double Value)>();
            foreach (var period in Trends.ReplyTrends[SelectedGrouping])
                if (period.MedianResponseMinutes is { } minutes)
                    medians.Add((LabelOf(period.PeriodStart), minutes));
            return medians;
        });

    protected bool HasHourly => Trends.HourlyByYear.Count > 0;

    protected IReadOnlyList<HeatmapRowSeries> HourHeatmap => GetOrCompute(nameof(HourHeatmap), () => PlottedRows(HourRows));

    protected IReadOnlyList<HeatmapRowSeries> WeekdayHeatmap => GetOrCompute(nameof(WeekdayHeatmap), () => PlottedRows(WeekdayRows));

    protected int HeatmapHeight => HeatmapChartHeight(Trends.HourlyByYear.Count);

    protected ApexChartOptions<HeatmapCell> HourHeatmapOptions =>
        GetOrCompute(nameof(HourHeatmapOptions), () => BuildHeatmapOptions(HourRows, showDataLabels: false));

    protected ApexChartOptions<HeatmapCell> WeekdayHeatmapOptions =>
        GetOrCompute(nameof(WeekdayHeatmapOptions), () => BuildHeatmapOptions(WeekdayRows, showDataLabels: true));

    protected bool HasLowVolumeYears => HourRows.Any(row => row.IsLowVolume);

    private IReadOnlyList<YearRow> HourRows => GetOrCompute(nameof(HourRows), () => (IReadOnlyList<YearRow>)Trends.HourlyByYear
        .Select(year => new YearRow(
            year.Year,
            year.TotalForYear,
            [.. Enumerable.Range(0, 24).Select(hour => new HeatmapCell(ClockFormat.HourOfDay(hour), HeatmapValue(year.CountsByHour[hour], year.TotalForYear)))]))
        .ToList());

    private IReadOnlyList<YearRow> WeekdayRows => GetOrCompute(nameof(WeekdayRows), () => (IReadOnlyList<YearRow>)Trends.WeekdayByYear
        .Select(year => new YearRow(
            year.Year,
            year.TotalForYear,
            [.. WeekdayLabel.MondayFirst.Select(day => new HeatmapCell(WeekdayLabel.Full(day), HeatmapValue(year.CountsByWeekday[(int)day], year.TotalForYear)))]))
        .ToList());

    // The page writes two decimals and tells a tiny share from none; the rest only keeps the options short.
    private const int SentShareDecimals = 6;

    private static decimal HeatmapValue(int count, int total) =>
        total > 0 ? Math.Round(100m * count / total, SentShareDecimals, MidpointRounding.ToEven) : 0m;

    /// <summary>The color scale spans well-filled years only: a dozen-message year would wash every other row out. Its
    /// cells are capped for the color but keep their own share in labels and tooltip.</summary>
    internal static List<HeatmapRowSeries> PlottedRows(IReadOnlyList<YearRow> rows)
    {
        decimal? scaleTop = rows.Where(row => !row.IsLowVolume).SelectMany(row => row.Cells).Select(cell => (decimal?)cell.Value).Max();
        return
        [
            .. rows.Select(row => new HeatmapRowSeries(
                row.Label,
                row.IsLowVolume && scaleTop is { } top
                    ? [.. row.Cells.Select(cell => cell with { Value = Math.Min(cell.Value, top) })]
                    : [.. row.Cells])),
        ];
    }

    internal sealed record YearRow(int Year, int Messages, IReadOnlyList<HeatmapCell> Cells)
    {
        public bool IsLowVolume => Messages < StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold;

        public string Label => IsLowVolume
            ? $"{Year.ToString(CultureInfo.InvariantCulture)} · {NumberFormat.Quantity(Messages, "message")}"
            : Year.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Labels and tooltip read each share from the rows: a low-volume row plots capped values.</summary>
    private static ApexChartOptions<HeatmapCell> BuildHeatmapOptions(IReadOnlyList<YearRow> rows, bool showDataLabels)
    {
        string shares = JsonSerializer.Serialize(rows.Select(row => row.Cells.Select(cell => cell.Value)));
        string formatter = SharePercentJs.Replace(SharesPlaceholder, shares);
        return CreateHeatmapOptions<HeatmapCell>(
            rows.Count > 0 ? [.. rows.Select(row => row.IsLowVolume ? HeatmapPalette.LowVolumeCell : HeatmapPalette.Cell)] : [HeatmapPalette.Cell],
            dataLabelColors: rows.Count > 0
                ? [.. rows.Select(row => row.IsLowVolume ? HeatmapPalette.LowVolumeCellLabel : HeatmapPalette.CellLabel)]
                : [HeatmapPalette.CellLabel],
            gridBorderColor: HeatmapPalette.GridBorder,
            showDataLabels: showDataLabels,
            valueFormatterJs: (formatter.Replace(ZeroTextPlaceholder, "''"), formatter.Replace(ZeroTextPlaceholder, "undefined")),
            showLegend: false);
    }

    private const string SharesPlaceholder = "YEAR_SHARES";

    // An empty cell carries no label, as in the weekday-and-hour heatmap; its tooltip still reads 0%.
    private const string ZeroTextPlaceholder = "ZERO_TEXT";

    private const string SharePercentJs = """
        function (val, opts) {
            var shares = YEAR_SHARES;
            var row = opts ? shares[opts.seriesIndex] : undefined;
            var share = row ? row[opts.dataPointIndex] : val;
            if (share === undefined || share === null) return '';
            var zeroText = ZERO_TEXT;
            if (share === 0 && zeroText !== undefined) return zeroText;
            if (typeof share !== 'number' || !isFinite(share)) return share;
            return regionalFormat.numberFloored(share, 2) + '%';
        }
        """;
}
