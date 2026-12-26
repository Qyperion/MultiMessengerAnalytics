namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>The colors of the run's ring and, through the view's CSS variables, of its chat tiles; a stopped run
/// stays blue.</summary>
public static class GlobalRunColors
{
    public const string InProgress = AntPresetColors.Blue6;
    public const string Done = AntPresetColors.Green6;
    public const string Failed = AntPresetColors.Red5;

    /// <summary>A chat already up to date: as good as summarized, so a paler shade of the same green.</summary>
    public const string Skipped = AntPresetColors.Green3;

    /// <summary>The dashed outline of a chat with no message of a person to summarize.</summary>
    public const string Empty = AntPresetColors.Gray6;

    /// <summary>A chat dropped from Global: filled, as it had a summary, and gray, as nothing went wrong.</summary>
    public const string Removed = AntPresetColors.Gray6;
}
