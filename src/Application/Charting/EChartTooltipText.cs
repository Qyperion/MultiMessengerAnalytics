using System.Net;

namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>The parts of a tooltip written as a string formatter.</summary>
public static class EChartTooltipText
{
    /// <summary>Stands between the two names of an undirected pair.</summary>
    public const string PairSign = "⇄";

    // ECharts inserts a string formatter as HTML and fills its {a}…{e} placeholders.
    public static string Of(string text) =>
        WebUtility.HtmlEncode(text).Replace("{", "&#123;", StringComparison.Ordinal).Replace("}", "&#125;", StringComparison.Ordinal);
}
