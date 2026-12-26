using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>A Highlights card's value, the line under it and the message it quotes.</summary>
public readonly record struct KpiText(string Value, string Caption, string? Quote = null)
{
    public static KpiText Missing { get; } = new(Placeholder.Missing, string.Empty);
}

/// <summary>The Highlights cards a chat and a channel both show, worded alike.</summary>
public static class SharedHighlights
{
    public static KpiText DaysOf(TimePeriod? period) => period is { } shown
        ? new(NumberFormat.Quantity(shown.PeriodDuration, "day"), PeriodLabel.DayRange(shown))
        : KpiText.Missing;

    /// <param name="shownWords">The analysis's top words as the reader's common-words choice leaves them.</param>
    /// <returns>Null, and the card left out, below <see cref="StatisticsDisplayConstants.Highlights.MinUsesForTopWord"/> uses.</returns>
    public static KpiText? TopWord(IEnumerable<WordElement> shownWords) =>
        shownWords.FirstOrDefault() is { Count: >= StatisticsDisplayConstants.Highlights.MinUsesForTopWord } word
            ? new(word.Word, TopWordLabel.Caption(word.Count))
            : null;

    /// <summary>Null, and the card left out, below <see cref="StatisticsDisplayConstants.Highlights.MinUsesForTopEmoji"/>
    /// uses.</summary>
    public static KpiText? TopEmoji(EmojiHighlight? emoji) =>
        emoji is { Count: >= StatisticsDisplayConstants.Highlights.MinUsesForTopEmoji } top
            ? new(top.Emoji, TopEmojiLabel.Caption(top.Count))
            : null;

    public static string BusiestHour(HourHighlight? busiest) =>
        busiest is { } hour ? HourRange.Of(hour.Hour) : Placeholder.Missing;
}
