using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>Non-numbers pass through unchanged, so a digit-only category name (a name-less member's id) is never
/// grouped. The browser twins of <c>NumberFormat</c>, through <c>wwwroot/js/regional-format.js</c>.</summary>
internal static class ApexFormatterJs
{
    public static string Number(string returnExpression, string nullResult = "''") => $$"""
        function(val) {
            if (val === undefined || val === null) return {{nullResult}};
            if (typeof val !== 'number' || !isFinite(val)) return val;
            return {{returnExpression}};
        }
        """;

    public static string FixedDecimals(int decimals) =>
        Number(string.Create(CultureInfo.InvariantCulture, $"regionalFormat.number(val, {decimals})"));

    public static string UpToDecimals(int decimals, string nullResult = "''") =>
        Number(string.Create(CultureInfo.InvariantCulture, $"regionalFormat.numberUpTo(val, {decimals})"), nullResult);

    public static string PercentUpToDecimals(int decimals, string nullResult = "''") =>
        Number(string.Create(CultureInfo.InvariantCulture, $"regionalFormat.numberUpTo(val, {decimals}) + '%'"), nullResult);

    /// <summary>Every label of a series with the same decimals, so "5,0%" stands beside "5,7%" rather than "5".</summary>
    public static string PercentFixedFloored(int decimals) =>
        Number(string.Create(CultureInfo.InvariantCulture, $"regionalFormat.numberFloored(val, {decimals}) + '%'"));

    /// <summary>A value too small for the last decimal reads "&lt;0,1%" rather than "0%", which would claim there is none.</summary>
    public static string PercentUpToDecimalsFloored(int decimals) =>
        Number(string.Create(CultureInfo.InvariantCulture, $"regionalFormat.numberUpToFloored(val, {decimals}) + '%'"));

    private const string WholeOrOneDecimal = "regionalFormat.number(val, val % 1 === 0 ? 0 : 1)";

    public static string ValueAxis { get; } = Number(WholeOrOneDecimal);

    public const string TooltipValue = "regionalFormat.tooltipValue(val)";

    public static string Tooltip { get; } = Number(TooltipValue);

    /// <summary>For a chart of two series that do not share a unit: each expression formats its own series. A shared
    /// tooltip lists both series even where one has no value, hence the placeholder.</summary>
    public static string BySeries(string firstExpression, string secondExpression) => $$"""
        function(val, opts) {
            if (val === undefined || val === null) return '{{Placeholder.Missing}}';
            if (typeof val !== 'number' || !isFinite(val)) return val;
            return opts && opts.seriesIndex === 1 ? {{secondExpression}} : {{firstExpression}};
        }
        """;

    /// <summary>For a bar stacked to 100%: the series' own count, then its share of the row, which ApexCharts keeps
    /// apart from the value.</summary>
    public const string CountWithShareOfRow = """
        function(val, opts) {
            if (typeof val !== 'number' || !isFinite(val)) return val;
            var shares = opts && opts.w ? opts.w.globals.seriesPercent : null;
            var share = shares && shares[opts.seriesIndex] ? shares[opts.seriesIndex][opts.dataPointIndex] : null;
            var count = regionalFormat.number(val, 0);
            return typeof share === 'number' ? count + ' · ' + regionalFormat.numberUpToFloored(share, 1) + '%' : count;
        }
        """;

    /// <summary>The browser twin of <c>BarLabel.Name</c> for any length: ApexCharts cuts a long category name itself,
    /// too early and with "...". Pair it with <see cref="FullCategoryName"/> as the tooltip title.</summary>
    /// <param name="maxChars">In Unicode code points, as <c>Array.from</c> counts them.</param>
    public static string CutName(int maxChars) => string.Create(CultureInfo.InvariantCulture, $$"""
        function(val) {
            if (typeof val !== 'string') return val;
            var chars = Array.from(val);
            if (chars.length <= {{maxChars}}) return val;
            return chars.slice(0, {{maxChars - 1}}).join('').trimEnd() + '…';
        }
        """);

    /// <summary>A tooltip title would otherwise go through the axis formatter and show the cut name too. Read from
    /// the point: on a column chart the axis labels are the category numbers. ApexCharts sets the title as HTML, so the
    /// name of a chat or a member is escaped.</summary>
    public const string FullCategoryName = """
        function(val, opts) {
            var series = opts && opts.w && opts.w.config.series[opts.seriesIndex];
            var point = series && series.data && series.data[opts.dataPointIndex];
            var name = point && typeof point.x === 'string' ? point.x : val;
            return typeof name === 'string' ? apexTooltip.encode(name) : name;
        }
        """;

    public static string DataLabel { get; } = UpToDecimals(3);

    /// <summary>For a tick of an axis of shares: one past 100 % only leaves room for the longest bar's label, so it goes
    /// without a number.</summary>
    private const string PercentTick = "val > 100 ? '' : " + WholeOrOneDecimal + " + '%'";

    public static string PercentAxis { get; } = Number(PercentTick);

    /// <summary>A JS expression over <c>val</c>: a share as <c>NumberFormat.PercentValue</c> writes it in the tables.</summary>
    public const string TwoDecimalPercent = "regionalFormat.numberFloored(val, 2) + '%'";

    public static string PercentTooltip { get; } = Number(TwoDecimalPercent);

    /// <summary>For shares rounded to two decimals on the server: a whole share reads "25%", not "25,00%".</summary>
    public static string ShareTooltip { get; } = Number(TooltipValue + " + '%'");

    public static string SecondsAsDuration { get; } = Number("regionalFormat.duration(val)");

    public static string MinutesAsDuration { get; } = Number("regionalFormat.durationToTheMinute(val)");

    /// <summary>A tick of whole minutes: its zero starts the axis, it is not a time under a minute.</summary>
    public static string MinutesAsDurationTick { get; } = Number("regionalFormat.duration(val * 60)");

    /// <summary>For a mirrored bar chart, whose left side carries negated values.</summary>
    public static string Magnitude(string returnExpression) => $$"""
        function(val) {
            if (val === undefined || val === null) return '';
            if (typeof val !== 'number' || !isFinite(val)) return val;
            val = Math.abs(val);
            return {{returnExpression}};
        }
        """;

    public static string MagnitudeAxis { get; } = Magnitude(WholeOrOneDecimal);

    public static string MagnitudePercentAxis { get; } = Magnitude(PercentTick);

    public static string MagnitudeLabel { get; } = Magnitude("regionalFormat.numberUpTo(val, 3)");

    public static string MagnitudePercentLabel { get; } = Magnitude("regionalFormat.numberFloored(val, 1) + '%'");

    public static string MagnitudeTooltip { get; } = Magnitude("regionalFormat.tooltipValue(val)");

    public static string MagnitudePercentTooltip { get; } = Magnitude(TwoDecimalPercent);

    /// <summary>For a file a spreadsheet reads, so with no separators of the regional format.</summary>
    public static string MagnitudeCsvValue { get; } = Magnitude("val");
}
