using ApexCharts;

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    public static ApexChartOptions<TViewModel> CreateRadarChartOptions<TViewModel>(IReadOnlyCollection<string>? colors = null)
        where TViewModel : class
    {
        var options = CreateCircularChartOptions<TViewModel>(colors);

        // A radar's series are whole polygons, not shares of one total, so its legend keeps hiding them.
        options.Legend = new Legend { Position = CircularLegendPosition };
        options.Yaxis = [new YAxis { Labels = new YAxisLabels { Formatter = ApexFormatterJs.ValueAxis } }];
        return options;
    }

    private const int RadarStrokeWidth = 2;
    private const double RadarFillOpacity = 0.3;
    private const int RadarMarkerSize = 4;

    public static ApexChartOptions<TViewModel> UseRadarLook<TViewModel>(ApexChartOptions<TViewModel> options)
        where TViewModel : class
    {
        options.Stroke ??= new Stroke();
        options.Stroke.Width = RadarStrokeWidth;
        options.Fill = new Fill { Opacity = new List<double> { RadarFillOpacity } };
        options.Markers = new Markers { Size = RadarMarkerSize };
        return options;
    }

    private static readonly string LeaderShareAxisFormatterJs =
        ApexFormatterJs.Number("regionalFormat.numberUpTo(val * 100, 0) + '%'");

    private static readonly string LeaderShareTooltipFormatterJs =
        ApexFormatterJs.Number("regionalFormat.numberUpTo(val * 100, 1) + '% of the leader'");

    private const int LeaderShareTickAmount = 5;

    // Auto-sized, the polygon stays small in the card; this is ~80% of a 360 px chart's shortest side.
    private const int LeaderRelativeRadarSize = 140;

    // So the legend doesn't push the polygon out of the card.
    private const int LeaderRelativeRadarOffsetY = -10;

    /// <summary>Values are shares of each axis's leader (leader = 1).</summary>
    public static ApexChartOptions<TViewModel> CreateLeaderRelativeRadarOptions<TViewModel>(IReadOnlyCollection<string> colors)
        where TViewModel : class
    {
        var options = UseRadarLook(CreateRadarChartOptions<TViewModel>(colors));
        options.Chart.OffsetY = LeaderRelativeRadarOffsetY;
        // A side with nothing on any axis is left off, and the polygon left alone still needs its name.
        options.Legend.ShowForSingleSeries = true;
        options.PlotOptions = new PlotOptions { Radar = new PlotOptionsRadar { Size = LeaderRelativeRadarSize } };
        options.Tooltip.Y.Formatter = LeaderShareTooltipFormatterJs;
        var valueAxis = options.Yaxis[0];
        valueAxis.Min = 0;
        valueAxis.Max = 1;
        valueAxis.TickAmount = LeaderShareTickAmount;
        valueAxis.Labels.Formatter = LeaderShareAxisFormatterJs;
        return options;
    }
}
