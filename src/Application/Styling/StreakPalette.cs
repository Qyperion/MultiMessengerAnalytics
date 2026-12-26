namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>Bands laid over a volume chart: a streak in green, a silence in red, each with a label and a legend swatch
/// that stay readable on the band.</summary>
public static class StreakPalette
{
    public static readonly string StreakBand = HexColor.Parse(AntPresetColors.Green6).ToRgba(0.55);
    public const string StreakLabel = AntPresetColors.Green8;
    public const string StreakLegend = AntPresetColors.Green4;

    public static readonly string SilenceBand = HexColor.Parse(AntPresetColors.Red5).ToRgba(0.16);
    public const string SilenceLabel = AntPresetColors.Red7;
    public const string SilenceLegend = AntPresetColors.Red2;
}
