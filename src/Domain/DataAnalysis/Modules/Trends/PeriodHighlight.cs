using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary>Words and emoji below <see cref="StatisticsConstants.Words.MinTopUses"/> uses are left out.</summary>
public sealed record PeriodHighlight
{
    public required DateTime PeriodStart { get; init; }
    public int MessagesCount { get; init; }

    /// <summary>Cut by <see cref="CommonWordsExtensions.TakeKeepingCommonWords(IEnumerable{WordElement}, int)"/>,
    /// so the top word is the first one shown with or without common words.</summary>
    public IReadOnlyList<WordElement> TopWords { get; init; } = [];

    public string TopEmoji { get; init; } = string.Empty;
    public int TopEmojiCount { get; init; }
}
