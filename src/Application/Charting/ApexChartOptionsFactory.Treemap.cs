using ApexCharts;

using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    /// <summary>One color shaded by size, so the tiles read as parts of one whole; a tile names its item and number.</summary>
    public static ApexChartOptions<TViewModel> CreateTreemapOptions<TViewModel>(string color)
        where TViewModel : class
    {
        var options = CreateChartOptions<TViewModel>([color]);
        options.Chart.Toolbar = new Toolbar { Show = false };
        // A growing tile has no size yet when the chart reports it is drawn, and the labels are measured against it.
        options.Chart.Animations = new Animations { Enabled = false };
        options.Legend = new Legend { Show = false };
        options.PlotOptions = new PlotOptions
        {
            Treemap = new PlotOptionsTreemap
            {
                EnableShades = true,
                ShadeIntensity = TreemapShadeIntensity,
                // Keeps the font at full size; wwwroot/js/treemap-labels.js drops a label this had to cut or turn.
                DataLabels = new TreemapDataLabels { Format = Format.Truncate },
            },
        };
        options.DataLabels = new DataLabels
        {
            Enabled = true,
            Formatter = TreemapTileLabelJs,
            // The shades only lighten the color, so the text that reads on it reads on every tile.
            Style = new DataLabelsStyle { FontSize = TreemapLabelFontSize, Colors = [BarLabel.ColorOn(color)] },
        };
        return options;
    }

    private const double TreemapShadeIntensity = 0.45;
    private const string TreemapLabelFontSize = "13px";

    // One string: the truncate format joins an array of lines with commas.
    private const string TreemapTileLabelJs = """
        function(text, opts) {
            return text + ' · ' + regionalFormat.number(opts.value, 0);
        }
        """;
}
