namespace MultiMessengerAnalytics.Application.Styling;

public static class ChartNeutrals
{
    /// <summary>The white of the card under every chart, drawn where a mark lets it show through.</summary>
    public const string Background = AntPresetColors.Gray1;

    /// <summary>Under a scale label that sits on top of lines, so the lines dim behind it instead of crossing it.</summary>
    public const string LabelBackdrop = "rgba(255, 255, 255, 0.9)";

    /// <summary>Under a member's name written over the lines of the places chart: a little more see-through than
    /// <see cref="LabelBackdrop"/>, as that chart has always drawn it.</summary>
    public const string NameBackdrop = "rgba(255, 255, 255, 0.85)";

    /// <summary>A line between two members that belongs to neither: it has no direction to take a color from.</summary>
    public const string PairLine = AntPresetColors.Gray7;

    /// <summary>A line or a ring that points at one value of a chart without belonging to any series.</summary>
    public const string Mark = AntPresetColors.Gray7;

    public const string MarkLabelBorder = AntPresetColors.Gray6;

    public const string AxisLine = AntPresetColors.Gray5;

    /// <summary>An axis the lines of the data cross: it stands among them, so it is darker than <see cref="AxisLine"/>.</summary>
    public const string CrossedAxisLine = AntPresetColors.Gray6;

    public const string AxisLabel = AntPresetColors.Gray8;

    /// <summary>An axis name, a ring's value or a place tick: a label that steps back behind the chart's own labels.</summary>
    public const string SecondaryLabel = AntPresetColors.Gray7;

    /// <summary>A name or a metric written beside the marks rather than along an axis.</summary>
    public const string Label = AntPresetColors.Gray10;

    public const string SplitLine = AntPresetColors.Gray4;

    /// <summary>Split lines drawn one per place or per hour, so many that the usual shade would crowd the marks.</summary>
    public const string FaintSplitLine = AntPresetColors.Gray3;

    /// <summary>Behind the stretches of a chart that has nothing to draw there.</summary>
    public const string QuietBand = AntPresetColors.Gray2;

    /// <summary>A mark that steps back behind the colored ones, and the label on it.</summary>
    public const string MutedMark = AntPresetColors.Gray4;

    public const string MutedMarkLabel = AntPresetColors.Gray8;

    /// <summary>A large text behind the marks, such as the date a race has come to.</summary>
    public const string BackdropLabel = AntPresetColors.Gray6;

    /// <summary>The months of the period timeline outside the chosen period: a gray that leans to the blue of the chosen
    /// ones, as does <see cref="TimelineLabel"/>.</summary>
    public const string OutOfPeriod = "#c9d1dc";

    public const string TimelineLabel = "#5f6b7a";

    // Grays with no match in the Ant palette, kept as these charts have always drawn them: the nearest Ant grays were
    // tried on them and turned down.

    public const string FlowLabel = "#333";

    public const string HoverShadow = "#333";

    public const string CalendarDivider = "#ddd";

    public const string CalendarMonthLabel = "#555";

    public const string CalendarDayLabel = "#999";
}
