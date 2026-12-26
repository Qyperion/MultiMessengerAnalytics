using BlazorECharts.Options;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Styling;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>The button that saves an ECharts chart as a picture, where an ApexCharts chart keeps its menu: the top
/// right corner of the chart.</summary>
public static partial class EChartSaving
{
    public const string ButtonTitle = "Download PNG";

    /// <summary>ECharts draws the icon inside the toolbox box, lower and further in than the box's corner; these
    /// offsets take that back, so the icon sits where an ApexCharts chart keeps its menu.</summary>
    private const int TopPx = -12;

    private const int RightPx = 0;

    /// <summary>What the button takes of the chart's right edge: a legend that hugs that edge starts this far in.</summary>
    public const int ButtonWidthPx = 40;

    /// <summary>What the button takes of the chart's top edge: a plot that fills the whole chart starts this far down.</summary>
    public const int ButtonHeightPx = 28;

    // AntDesign's own tooltip, so the button's title reads like the page's other tips.
    private const string TitleTipBackground = "rgba(0, 0, 0, 0.75)";
    private const string TitleTipColor = AntPresetColors.Gray1;
    private const int TitleTipFontSize = 12;

    /// <summary>Twice the screen's pixels, so the picture stays sharp in a document.</summary>
    private const int PixelRatio = 2;

    /// <summary>ECharts' own default (Microsoft YaHei on Windows, sans-serif elsewhere) behind the flag font of the pages
    /// (fonts.css), which Windows needs to draw a flag emoji rather than the country's two letters; flag-font.js loads it
    /// before the first chart.</summary>
    public const string FontFamily = "\"Twemoji Country Flags\", \"Microsoft YaHei\", sans-serif";

    /// <summary>What a chart takes under its own options: the button, the tooltip component it names itself through,
    /// which a chart without a tooltip of its own would lack, and the font stack that draws flags.</summary>
    /// <param name="fileName">Without the extension.</param>
    public static ChartOptions Defaults(string fileName) => new()
    {
        Toolbox = Toolbox(fileName),
        // An array: the library merges a chart's own tooltip into a default object, which would hand it this
        // trigger, but lets it replace any other value whole.
        Tooltip = [new TooltipOption { Trigger = "none" }],
        TextStyle = new ChartOptionsTextStyle { FontFamily = FontFamily },
    };

    /// <param name="fileName">Without the extension.</param>
    public static ToolboxComponentOption Toolbox(string fileName) => new()
    {
        Top = TopPx,
        Right = RightPx,
        // ECharts' own caption under the icon would land on a legend or a label in the corner; a tooltip floats.
        ShowTitle = false,
        Tooltip = new ToolboxComponentOptionTooltip
        {
            Show = true,
            Formatter = ChartCallbacks.ButtonTitle,
            BackgroundColor = TitleTipBackground,
            BorderWidth = 0,
            TextStyle = new ComponentTooltipTextStyleOption { Color = TitleTipColor, FontSize = TitleTipFontSize },
        },
        Feature = new ToolboxComponentOptionFeature
        {
            SaveAsImage = new ToolboxSaveAsImageFeatureOption
            {
                Name = fileName,
                Title = ButtonTitle,
                Type = "png",
                PixelRatio = PixelRatio,
                BackgroundColor = ChartNeutrals.Background,
            },
        },
    };

    /// <summary>The component's name in words: "activity-theme-river" for <c>ActivityThemeRiver</c>.</summary>
    public static string FileNameOf(IComponent owner) =>
        WordStart().Replace(owner.GetType().Name, "-$0").ToLowerInvariant();

    [GeneratedRegex("(?<=[a-z0-9])[A-Z]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WordStart();
}
