namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public sealed record YearlyWords
{
    public int Year { get; init; }

    /// <summary>Keeps common words, so the word of the year is the first one shown with or without them.</summary>
    public IReadOnlyList<WordElement> TopWords { get; init; } = [];

    public IReadOnlyList<EmojiElement> TopEmojis { get; init; } = [];
}
