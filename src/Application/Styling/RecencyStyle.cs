using AntDesign;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>
/// Dormant is gray, never red (kept for errors), and darker than <see cref="UserColorsPalette.Others"/>, which a chart
/// already draws for a folded tail.
/// </summary>
public static class RecencyStyle
{
    public const string ActiveColor = AntPresetColors.Green6;
    public const string FadingColor = AntPresetColors.Gold6;
    public const string DormantColor = AntPresetColors.Gray7;

    /// <summary>An author no longer among a group's members: no degree of quiet, so apart from the three.</summary>
    public const string LeftLabel = "Left";

    public const string LeftColor = AntPresetColors.Purple5;

    public static TagColor LeftTagColor => AntDesign.TagColor.Purple;

    public static string Label(RecencyClass recency) => recency switch
    {
        RecencyClass.Active => "Active",
        RecencyClass.Fading => "Fading",
        _ => "Dormant",
    };

    public static string ChartColor(RecencyClass recency) => recency switch
    {
        RecencyClass.Active => ActiveColor,
        RecencyClass.Fading => FadingColor,
        _ => DormantColor,
    };

    public static TagColor TagColor(RecencyClass recency) => recency switch
    {
        RecencyClass.Active => AntDesign.TagColor.Green,
        RecencyClass.Fading => AntDesign.TagColor.Gold,
        _ => AntDesign.TagColor.Default,
    };
}
