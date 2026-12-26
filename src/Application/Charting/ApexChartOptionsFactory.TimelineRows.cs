using ApexCharts;

using System.Text.Json;

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    /// <summary>A named row per item with a bar between two dates on a shared time axis. The dates are wall-clock
    /// days carried as UTC, so a bar sits on its own days whatever the browser's time zone. Size the chart with
    /// <see cref="TimelineRowsHeight"/>.</summary>
    /// <param name="tooltipRows">Per row, in the order of the series: the lines of its tooltip, the first one the
    /// title. Plain text.</param>
    public static ApexChartOptions<TViewModel> CreateTimelineRowsOptions<TViewModel>(IEnumerable<IReadOnlyList<string>> tooltipRows)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>();
        options.Chart.Toolbar = new Toolbar { Show = false };
        options.Chart.Zoom = new Zoom { Enabled = false };
        options.Legend = new Legend { Show = false };
        options.DataLabels = new DataLabels { Enabled = false };
        options.PlotOptions = new PlotOptions
        {
            Bar = new PlotOptionsBar { Horizontal = true, BarHeight = TimelineRowBarHeight, BorderRadius = TimelineRowBarRadiusPx },
        };
        options.Xaxis = new XAxis { Type = XAxisType.Datetime, Labels = new XAxisLabels { DatetimeUTC = true } };
        options.Yaxis = [new YAxis { Labels = new YAxisLabels { MaxWidth = TimelineRowNameWidthPx, Formatter = ApexFormatterJs.CutName(TimelineRowNameMaxChars) } }];
        options.Grid = new Grid
        {
            Xaxis = new GridXAxis { Lines = new Lines { Show = true } },
            Yaxis = new GridYAxis { Lines = new Lines { Show = false } },
        };
        options.Tooltip.Custom = TimelineRowTooltipJs.Replace(
            TimelineRowTooltipPlaceholder,
            JsonSerializer.Serialize(tooltipRows.Select(lines => lines.Select(System.Net.WebUtility.HtmlEncode))));
        return options;
    }

    public static int TimelineRowsHeight(int rowCount) => rowCount * TimelineRowPitchPx + TimelineRowsAxisHeightPx;

    /// <summary>Left to itself, the axis of horizontal bars starts on a round number of milliseconds, and ApexCharts still
    /// labels the year or the month that number falls in: the label stands left of the plot, under the names. An axis from
    /// the first day of a year, or for a shorter span of a month, has no such label.</summary>
    /// <param name="end">Where the last bar ends: a bar ending at midnight takes no day after it.</param>
    public static ApexChartOptions<TViewModel> FitTimelineRowsAxis<TViewModel>(
        ApexChartOptions<TViewModel> options, DateTime first, DateTime end)
        where TViewModel : class
    {
        var last = end > first ? end.AddTicks(-1) : end;
        bool ticksYears = last >= first.AddYears(TimelineRowsYearAlignedFromYears);
        var axisStart = ticksYears ? new DateTime(first.Year, 1, 1) : new DateTime(first.Year, first.Month, 1);
        var axisEnd = ticksYears ? new DateTime(last.Year + 1, 1, 1) : new DateTime(last.Year, last.Month, 1).AddMonths(1);

        options.Xaxis ??= new XAxis();
        options.Xaxis.Min = ChartTime.ExactAxisMs(axisStart);
        options.Xaxis.Max = ChartTime.ExactAxisMs(axisEnd);
        return options;
    }

    // ApexCharts ticks years from about seven years on; aligning a shorter span to years would only waste its left part,
    // and the ticks of months, quarters and halves all start on a month.
    private const int TimelineRowsYearAlignedFromYears = 5;

    private const int TimelineRowPitchPx = 22;
    private const int TimelineRowsAxisHeightPx = 70;
    private const string TimelineRowBarHeight = "72%";
    private const double TimelineRowBarRadiusPx = 3;
    // Room past the cut name: ApexCharts estimates an emoji wider than it draws and would cut the name again with "...".
    // The axis stays as wide as its longest name.
    private const double TimelineRowNameWidthPx = 240;

    // About 150 px of a name; the tooltip has the whole of it.
    public const int TimelineRowNameMaxChars = 26;

    private const string TimelineRowTooltipPlaceholder = "TIMELINE_ROWS";

    private const string TimelineRowTooltipJs = """
        function (opts) {
            var rows = TIMELINE_ROWS;
            var row = rows[opts.dataPointIndex];
            return row ? apexTooltip.card(row[0], row.slice(1)) : '';
        }
        """;
}
