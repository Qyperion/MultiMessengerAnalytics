using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class MonthColumnsComponent : ComponentBase
{
    private const int GapPixels = 18;

    /// <summary>Of equal length.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<WrappedSeries> Series { get; set; } = default!;

    [Parameter] public IReadOnlyList<string>? Labels { get; set; }

    [Parameter] public int? PeakIndex { get; set; }

    [Parameter] public int? CurrentIndex { get; set; }

    [Parameter] public bool ShowValues { get; set; }

    [Parameter] public TimePeriod? Silence { get; set; }

    [Parameter] public int HeightPixels { get; set; } = 440;

    protected IReadOnlyList<int> Totals { get; private set; } = [];
    private IReadOnlyList<double> _heights = [];

    protected sealed record Band(string Style, int Days);

    protected Band? SilenceBand { get; private set; }

    protected override void OnParametersSet()
    {
        Totals = TotalsOf(Series);
        _heights = ColumnHeights(Totals);
        SilenceBand = Silence is { } silence && Totals.Count > 0 ? BandOf(silence) : null;
    }

    public static IReadOnlyList<int> TotalsOf(IReadOnlyList<WrappedSeries> series) => series.Count == 0
        ? []
        : Enumerable.Range(0, series[0].Values.Count).Select(column => series.Sum(one => one.Values[column])).ToList();

    public static IReadOnlyList<double> ColumnHeights(IReadOnlyList<int> totals)
    {
        int max = totals.Count == 0 ? 0 : totals.Max();
        return totals.Select(total => ProportionBarComponent.Percent(total, max)).ToList();
    }

    public static (int First, int Last) SilenceColumns(TimePeriod silence, IReadOnlyList<int> totals)
    {
        int first = Math.Clamp(silence.StartOfPeriod.Month - 1, 0, totals.Count - 1);
        int last = Math.Clamp(silence.EndOfPeriod.Month - 1, 0, totals.Count - 1);
        int quietFirst = totals[first] > 0 ? first + 1 : first;
        int quietLast = totals[last] > 0 ? last - 1 : last;
        return quietFirst <= quietLast ? (quietFirst, quietLast) : (first, last);
    }

    private Band BandOf(TimePeriod silence)
    {
        var (first, last) = SilenceColumns(silence, Totals);
        int count = Totals.Count;
        // The columns and their gaps share the plot evenly, so a column's left edge is index × (plot + gap) / count.
        var style = string.Create(CultureInfo.InvariantCulture,
            $"left: calc({first} * (100% + {GapPixels}px) / {count}); width: calc({last - first + 1} * (100% + {GapPixels}px) / {count} - {GapPixels}px);");
        return new Band(style, silence.PeriodDuration);
    }

    protected string PlotStyle => string.Create(CultureInfo.InvariantCulture, $"height: {HeightPixels}px;");

    protected string StackStyle(int column) => string.Create(CultureInfo.InvariantCulture,
        $"height: {WrappedCss.Number(_heights[column])}%; --wr-index: {column};");

    protected string ValueStyle(int column) => $"bottom: {WrappedCss.Number(_heights[column])}%; {WrappedCss.Order(3)}";

    protected string SegmentStyle(WrappedSeries series, int column) => string.Create(CultureInfo.InvariantCulture,
        $"flex: {series.Values[column]} 1 0; background: {ColorOf(series, column)};");

    private string ColorOf(WrappedSeries series, int column) => Series.Count > 1 ? series.Color
        : column == PeakIndex ? WrappedColors.Peak
        : column == CurrentIndex ? WrappedColors.Owner
        : series.Color;

    protected bool ShowsValueOf(int column) => ShowValues || column == PeakIndex;

    protected string? HighlightClass(int column) => column == PeakIndex || column == CurrentIndex ? "is-highlight" : null;

    protected string? ValueClass(int column) => column == PeakIndex ? "is-peak" : column == CurrentIndex ? "is-current" : null;

    protected string LabelOf(int column) => Labels is { } labels ? labels[column] : CalendarNames.ShortMonths[column];
}
