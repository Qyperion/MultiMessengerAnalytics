using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;

internal static class HighlightBuilders
{
    /// <summary><paramref name="messages"/> must not be empty.</summary>
    public static DayHighlight BiggestDay(IReadOnlyCollection<Message> messages, DayBoundary dayBoundary) =>
        messages
            .GroupBy(message => dayBoundary.DayOf(message.Date))
            .Select(group => new DayHighlight
            {
                Date = group.Key,
                MessagesCount = group.Count(),
                // A group from GroupBy always holds at least one message.
                FirstMessageId = group.Min(MessageOrder.Sent)!.MessageId,
            })
            .OrderByDescending(day => day.MessagesCount)
            .ThenBy(day => day.Date)
            .First();

    public static HourHighlight BusiestHour(DateStatistics dates)
    {
        int[] hourCounts = [.. dates.GroupedByHours.Select(hour => hour.MessagesCount)];
        int hour = BusiestBin.Of(hourCounts);
        return new HourHighlight { Hour = hour, MessagesCount = hourCounts[hour] };
    }

    // The weekdays run Sunday to Saturday, so a tie goes to the day earlier in that order.
    public static WeekdayHighlight BusiestWeekday(DateStatistics dates)
    {
        int day = BusiestBin.Of(dates.GroupedByDays);
        return new WeekdayHighlight { Day = (DayOfWeek)day, MessagesCount = dates.GroupedByDays[day] };
    }

    /// <summary>Keeps common words, so the first word shown is the top one with or without them.</summary>
    public static IReadOnlyList<WordElement> TopWords(WordsStatistics words) =>
        words.WordsCounts
            // Without the least length the favorite word is a one-letter conjunction.
            .Where(word => word.Word.Length >= StatisticsConstants.Words.DefaultMinWordLength)
            .TakeKeepingCommonWords(1);

    public static EmojiHighlight? TopEmoji(WordsStatistics words) =>
        words.EmojisCounts is [var top, ..] ? new EmojiHighlight { Emoji = top.Emoji, Count = top.Count } : null;
}
