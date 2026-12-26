using ApexCharts;

using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    /// <summary>Each kind of mark owns its annotations by id: marks of different kinds add up on one chart, and marking
    /// the same options again replaces only that kind.</summary>
    /// <returns>The marks of <paramref name="onChart"/> with those of <paramref name="kind"/> replaced by
    /// <paramref name="marks"/>.</returns>
    private static List<TMark> WithMarks<TMark>(List<TMark>? onChart, string kind, IEnumerable<TMark> marks)
        where TMark : IAnnotation
    {
        var own = marks.ToList();
        for (int index = 0; index < own.Count; index++)
            own[index].Id = MarkId(kind, index);
        return [.. (onChart ?? []).Where(mark => !IsOfKind(mark.Id, kind)), .. own];
    }

    /// <summary>A "▼" above the plot pointing at the column the median falls into, named beside it. No line runs down
    /// the column: ApexCharts draws annotations over the series, so it would cross the column's own number. A null
    /// <paramref name="medianColumn"/> takes the mark off.</summary>
    public static ApexChartOptions<TViewModel> MarkMedianColumn<TViewModel>(
        ApexChartOptions<TViewModel> options, IReadOnlyList<string> columns, int? medianColumn, string median)
        where TViewModel : class
    {
        var annotations = options.Annotations ??= new Annotations();
        annotations.Xaxis = WithMarks(annotations.Xaxis, MedianMarks, medianColumn is { } index && index >= 0 && index < columns.Count
            ? [MedianMark(columns[index], growsLeft: index > (columns.Count - 1) / 2.0, median)]
            : []);
        return options;
    }

    /// <summary>The pointer sits over the column's middle and the text grows away from it, toward the wider side of
    /// the plot: a label centered on the column would push the pointer off it, over the gap beside.</summary>
    private static AnnotationsXAxis MedianMark(string column, bool growsLeft, string median) => new()
    {
        X = column,
        BorderWidth = 0,
        Label = new Label
        {
            Text = growsLeft ? $"Median {median} {MedianPointer}" : $"{MedianPointer} Median {median}",
            Orientation = Orientation.Horizontal,
            TextAnchor = growsLeft ? TextAnchor.End : TextAnchor.Start,
            OffsetX = growsLeft ? MedianPointerHalfWidthPx : -MedianPointerHalfWidthPx,
            OffsetY = MedianLabelOffsetY,
            BorderColor = "transparent",
            Style = new Style { Background = ChartNeutrals.Background, Color = AxisTextColor, FontSize = MarkLabelFontSize },
        },
    };

    private const string MedianPointer = "▼";

    /// <summary>Half the pointer's advance at <see cref="MarkLabelFontSize"/>, measured in the browser (11.9 px).</summary>
    private const int MedianPointerHalfWidthPx = 6;

    /// <summary>A ring on the peak period of the chart's first series, named beside it. A null
    /// <paramref name="peak"/> takes the mark off.</summary>
    /// <param name="yAxisIndex">The axis the first series is measured on.</param>
    public static ApexChartOptions<TViewModel> MarkPeak<TViewModel>(
        ApexChartOptions<TViewModel> options, PeriodPeak? peak, int periodCount, int yAxisIndex = 0)
        where TViewModel : class
    {
        var annotations = options.Annotations ??= new Annotations();
        annotations.Points = WithMarks(annotations.Points, PeakMarks, peak is null
            ? []
            :
            [
                new AnnotationsPoint
                {
                    X = peak.Period,
                    Y = (double)peak.Value,
                    SeriesIndex = 0,
                    YAxisIndex = yAxisIndex,
                    Marker = new AnnotationMarker
                    {
                        Size = PeakMarkerSizePx,
                        FillColor = ChartNeutrals.Background,
                        StrokeColor = ChartNeutrals.Mark,
                        StrokeWidth = 2,
                    },
                    Label = new Label
                    {
                        Text = $"Peak · {peak.Period} · {NumberFormat.Integer((double)peak.Value)}",
                        TextAnchor = EdgeAwareAnchor(peak.Index, periodCount, PeakLabelEdgeShare),
                        BorderColor = ChartNeutrals.MarkLabelBorder,
                        Style = new Style { Background = ChartNeutrals.Background, Color = AxisTextColor, FontSize = MarkLabelFontSize },
                    },
                },
            ]);
        return options;
    }

    /// <summary>A label centered on its mark would run past the plot's edge near either end of the axis, so there it
    /// grows inward from the mark.</summary>
    private static TextAnchor EdgeAwareAnchor(int index, int count, double edgeShare)
    {
        int edge = (int)Math.Floor((count - 1) * edgeShare);
        if (count > 1 && index <= edge)
            return TextAnchor.Start;
        return count > 1 && index >= count - 1 - edge ? TextAnchor.End : TextAnchor.Middle;
    }

    /// <summary>Lifts the label off the plot's top edge into the band ApexCharts keeps for the toolbar.</summary>
    private const int MedianLabelOffsetY = -18;

    private const double PeakMarkerSizePx = 4;

    /// <summary>The share of the period axis, at either end, where a centered peak label would not fit.</summary>
    private const double PeakLabelEdgeShare = 0.06;

    private const string MarkLabelFontSize = "12px";

    private static string MarkId(string kind, int index) =>
        string.Create(CultureInfo.InvariantCulture, $"{kind}{MarkIdSeparator}{index}");

    private static bool IsOfKind(string? id, string kind) =>
        id is not null && id.StartsWith(kind + MarkIdSeparator, StringComparison.Ordinal);

    private const char MarkIdSeparator = '_';

    private const string LowVolumeMarks = "low-volume";
    private const string OutlierMarks = "outlier";
    private const string LineLevelMarks = "line-level";
    private const string MedianMarks = "median";
    private const string PeakMarks = "peak";
}
