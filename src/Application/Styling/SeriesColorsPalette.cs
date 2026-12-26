namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>Never blue or green: those are the two sides of every private dialog.</summary>
public static class SeriesColorsPalette
{
    /// <summary>Kept apart from <see cref="UserColorsPalette.Aggregate"/>, the "All" line.</summary>
    public const string WholeConversation = "#5f7388";

    /// <summary>A given split always puts the same side first, so it reads alike on every chart.</summary>
    public const string FirstCategory = AntPresetColors.Purple6;

    public const string SecondCategory = AntPresetColors.Cyan6;

    public static IReadOnlyList<string> CategoryPair { get; } = [FirstCategory, SecondCategory];
}
