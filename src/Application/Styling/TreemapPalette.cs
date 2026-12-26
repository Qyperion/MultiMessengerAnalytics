namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>Not blue or green, the two sides of a private dialog: a treemap's tiles are hosts, files or sources, not
/// people.</summary>
public static class TreemapPalette
{
    /// <summary>Shaded lighter as a tile gets smaller.</summary>
    public const string Tile = AntPresetColors.Cyan6;

    public const string Rest = UserColorsPalette.Others;
}
