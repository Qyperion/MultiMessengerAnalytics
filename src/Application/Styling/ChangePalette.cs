namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>A rise in green and a fall in red, each with a darker shade for its label, which stays readable beside the
/// bar on the white card.</summary>
public static class ChangePalette
{
    public const string Rise = AntPresetColors.Green5;
    public const string RiseLabel = AntPresetColors.Green7;

    public const string Fall = AntPresetColors.Red4;
    public const string FallLabel = AntPresetColors.Red7;

    /// <summary>The level a run of changes starts from, neither a rise nor a fall.</summary>
    public const string Level = SeriesColorsPalette.WholeConversation;

    public const string Connector = AntPresetColors.Gray6;
}
