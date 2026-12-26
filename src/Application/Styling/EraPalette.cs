namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>Eras behind a line: two faint fills that alternate, so a boundary shows without either era reading as
/// better or worse.</summary>
public static class EraPalette
{
    public static readonly string EvenBand = HexColor.Parse(AntPresetColors.Blue6).ToRgba(0.07);
    public static readonly string OddBand = HexColor.Parse(AntPresetColors.Gold6).ToRgba(0.10);

    public const string BandLabel = AntPresetColors.Gray8;
    public const string Level = AntPresetColors.Gray10;
}
