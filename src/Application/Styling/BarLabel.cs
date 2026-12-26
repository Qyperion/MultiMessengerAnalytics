namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>
/// One rule for the HTML bars and the ApexCharts ranked bars, whose JavaScript formatters are built from these
/// constants.
/// </summary>
public static class BarLabel
{
    public const string Dark = AntPresetColors.Gray10;
    public const string Light = AntPresetColors.Gray1;

    /// <summary>WCAG luminance, a little above the even point so the primary blue keeps white labels.</summary>
    public const double DarkFromLuminance = 0.3;

    /// <summary>In Unicode code points, as JavaScript's <c>Array.from</c> counts them.</summary>
    public const int NameMaxChars = 32;

    // The server cannot measure text: an HTML bar's 12 px semibold name is estimated from its length, a little wider
    // than names in Latin and Cyrillic come out, and its padding on each side.
    private const double HtmlCharWidthPx = 7;
    private const double HtmlPaddingPx = 8;

    /// <summary>Any notation but "#rrggbb" gets <see cref="Light"/>.</summary>
    public static string ColorOn(string? fill) =>
        HexColor.TryParse(fill, out var color) && color.RelativeLuminance > DarkFromLuminance ? Dark : Light;

    public static bool FitsInHtmlBar(string label, double widthPx) =>
        label.EnumerateRunes().Count() * HtmlCharWidthPx + 2 * HtmlPaddingPx <= widthPx;

    public static string Name(string name)
    {
        var runes = name.EnumerateRunes().ToList();
        if (runes.Count <= NameMaxChars)
            return name;

        return string.Concat(runes.Take(NameMaxChars - 1)).TrimEnd() + "…";
    }
}
