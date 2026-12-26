using System.Globalization;
using System.Runtime.CompilerServices;

namespace MultiMessengerAnalytics.Application.Utilities;

public static class NumberFormat
{
    // Per call, never cached: it tracks the circuit's regional format. Every negative number takes the typographic
    // minus (U+2212) whatever the culture's own sign, so deltas, tables and axes read alike.
    private static CultureInfo DisplayCulture => WithTypographicMinus.GetValue(CultureInfo.CurrentCulture, CloneWithTypographicMinus);

    private static readonly ConditionalWeakTable<CultureInfo, CultureInfo> WithTypographicMinus = [];

    private static CultureInfo CloneWithTypographicMinus(CultureInfo culture)
    {
        var clone = (CultureInfo)culture.Clone();
        clone.NumberFormat.NegativeSign = Minus;
        return CultureInfo.ReadOnly(clone);
    }

    private const double SmallestShownPercent = 0.01;
    private const double SmallestShownAverage = 0.01;

    private const string Minus = "−";

    private static readonly string[] CountWords =
        ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven"];

    /// <summary>Input is a fraction (0.05 = 5%).</summary>
    public static string Percent(double fraction)
    {
        var percent = fraction * 100.0;
        var abs = Math.Abs(percent);
        return abs switch
        {
            0 => "0%",
            >= SmallestShownPercent => percent.ToString("N2", DisplayCulture) + "%",
            _ => Floored(percent, Decimal2(SmallestShownPercent)) + "%",
        };
    }

    /// <summary>Input is already in percent form (5.0 = 5%).</summary>
    public static string PercentValue(double percentValue) => Percent(percentValue / 100.0);

    /// <summary>Input is a fraction (0.05 = 5%).</summary>
    public static string WholePercent(double fraction) => $"{Integer(fraction * 100)}%";

    public static string SignedInteger(long value) => Signed(value, Integer(Math.Abs(value)));

    /// <summary>Input is a fraction (0.05 = 5%).</summary>
    public static string SignedPercent(double fraction) => Signed(fraction, Percent(Math.Abs(fraction)));

    /// <summary>Input is already in percent form (5.0 = 5%).</summary>
    public static string SignedPercentValue(double percentValue) => SignedPercent(percentValue / 100.0);

    /// <summary>The difference between two shares, both in percent form (5.0 = 5%).</summary>
    public static string SignedPercentagePoints(double points) => $"{Signed(points, Average(Math.Abs(points)))} pp";

    private static string Signed(double value, string magnitude) => value switch
    {
        > 0 => "+" + magnitude,
        < 0 => Minus + magnitude,
        _ => magnitude,
    };

    public static string Average(double value) =>
        value != 0 && Math.Abs(value) < SmallestShownAverage
            ? Floored(value, Decimal2(SmallestShownAverage))
            : Decimal2(value);

    private static string Floored(double value, string smallestShown) =>
        $"{(value < 0 ? Minus : "")}<{smallestShown}";

    public static string Compact(double value) => Compact(value, "0.#");

    /// <summary>For a column: from a thousand on always one decimal, so "18,0K" lines up under "27,7K".</summary>
    public static string CompactInColumn(double value) => Compact(value, "0.0");

    private static string Compact(double value, string scaledFormat)
    {
        var abs = Math.Abs(value);
        if (abs < 1_000)
            return Integer(value);

        (double scaled, string suffix) = abs switch
        {
            >= 1_000_000_000 => (value / 1_000_000_000, "B"),
            >= 1_000_000 => (value / 1_000_000, "M"),
            _ => (value / 1_000, "K"),
        };

        return scaled.ToString(scaledFormat, DisplayCulture) + suffix;
    }

    public static string Integer(long value) => value.ToString("N0", DisplayCulture);

    public static string Integer(double value) => Fixed(Math.Round(value, MidpointRounding.ToEven), 0);

    /// <summary>Both ends included; a range of one value is that value.</summary>
    public static string IntegerRange(long from, long to) => from == to ? Integer(from) : $"{Integer(from)}–{Integer(to)}";

    public static string Quantity(long value, string singular, string? plural = null) =>
        $"{Integer(value)} {Noun(value, singular, plural)}";

    public static string InWords(int value) => value >= 0 && value < CountWords.Length ? CountWords[value] : Integer(value);

    public static string InWordsCapitalized(int value)
    {
        var words = InWords(value);
        return char.ToUpperInvariant(words[0]) + words[1..];
    }

    public static string Noun(long value, string singular, string? plural = null) =>
        value == 1 ? singular : plural ?? singular + "s";

    public static string Ordinal(int value)
    {
        int lastTwoDigits = Math.Abs(value) % 100;
        string suffix = lastTwoDigits is >= 11 and <= 13
            ? "th"
            : (lastTwoDigits % 10) switch
            {
                1 => "st",
                2 => "nd",
                3 => "rd",
                _ => "th",
            };
        return $"{Integer(value)}{suffix}";
    }

    /// <summary>Both at the noise floor read "1.00×"; a zero denominator alone is "∞×".</summary>
    public static string Times(double numerator, double denominator)
    {
        if (Math.Abs(denominator) < 1e-9)
            return Math.Abs(numerator) < 1e-9 ? Times(1) : "∞×";

        return Times(numerator / denominator);
    }

    public static string Times(double ratio) => $"{Decimal2(ratio)}×";

    /// <summary>For a factor set by a rule: no forced decimals, unlike <see cref="Times(double)"/>.</summary>
    public static string Factor(double factor) => $"{UpToOneDecimal(factor)}×";

    public static string UpToOneDecimal(double value) => UpToDecimals(value, 1);

    public static string UpToDecimals(double value, int decimals)
    {
        var shown = Math.Round(value, decimals, MidpointRounding.AwayFromZero) == 0 ? 0 : value;
        return shown.ToString("#,0." + new string('#', decimals), DisplayCulture);
    }

    /// <summary>A median of whole values is itself whole or halfway between two.</summary>
    public static string Median(double value) => UpToOneDecimal(value);

    public static string Decimal3(double value) => Fixed(value, 3);

    public static string Decimal2(double value) => Fixed(value, 2);

    public static string Decimal1(double value) => Fixed(value, 1);

    // A zero carries no decimals, like "0%"; a negative value rounding to zero drops its minus, never reading "−0.00".
    private static string Fixed(double value, int decimals)
    {
        if (value == 0)
            return "0";

        var shown = Math.Round(value, decimals, MidpointRounding.AwayFromZero) == 0 ? Math.Abs(value) : value;
        return shown.ToString("N" + decimals.ToString(CultureInfo.InvariantCulture), DisplayCulture);
    }
}
