namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>Every heatmap, member- and year-colored ones too, writes cell values in <see cref="CellLabel"/>.</summary>
public static class HeatmapPalette
{
    public const string Cell = "#7DB5EC";
    public const string CellLabel = "#000000";
    public const string GridBorder = "#81B8ED";
    public const string LowVolumeCell = AntPresetColors.Gray6;
    public const string LowVolumeCellLabel = AntPresetColors.Gray7;

    /// <summary>Fewest to most, for a heatmap that draws its color scale next to the cells.</summary>
    public static IReadOnlyList<string> Scale { get; } = ["#f5faff", "#bae0ff", "#69b1ff", "#1677ff", "#003eb3"];

    public const string HoveredCellBorder = AntPresetColors.Gray10;

    /// <summary>Fewest to most where an empty cell is left blank: the palest step still stands out from the card.</summary>
    public static IReadOnlyList<string> ScaleOnBlank { get; } = ["#bae0ff", "#69b1ff", "#1677ff", "#0958d9", "#002c8c"];
}
