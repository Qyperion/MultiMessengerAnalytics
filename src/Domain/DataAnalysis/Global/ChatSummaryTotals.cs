using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>A new field must also be merged in the summing constructor.</summary>
public abstract record ChatSummaryTotals
{
    public int MessagesCount { get; init; }
    public int TextMessagesCount { get; init; }
    public int WordsCount { get; init; }
    public long CharsCount { get; init; }
    public int LinesCount { get; init; }
    public int ForwardedMessagesCount { get; init; }
    public int MicroMessagesCount { get; init; }
    public int LongMessagesCount { get; init; }

    public MediaCounts MediaCounts { get; init; } = MediaCounts.None;

    // Voice and video notes included, as in MediaStatistics.
    public int TotalMediaCount => MediaCounts.Total;
    public ByteSize TotalMediaSize { get; init; }
    public int LinksCount { get; init; }

    // One-to-one calls only; group calls are out of summary scope.
    public int AudioCallsCount { get; init; }
    public int VideoCallsCount { get; init; }
    public int CallsCount => AudioCallsCount + VideoCallsCount;
    public int CompletedCallsCount { get; init; }
    public int MissedCallsCount { get; init; }
    public int DeclinedCallsCount { get; init; }
    public long AudioCallsDurationSeconds { get; init; }
    public long VideoCallsDurationSeconds { get; init; }
    public long CallsDurationSeconds => AudioCallsDurationSeconds + VideoCallsDurationSeconds;

    /// <summary>Completed calls whose length the source keeps, as <c>CallStatistics.TimedCallsCount</c>.</summary>
    public int TimedCallsCount { get; init; }

    /// <summary>Calls were answered, yet the source kept the length of none: the call time is unknown, not zero.</summary>
    public bool CallsDurationUnknown => CompletedCallsCount > 0 && TimedCallsCount == 0;

    public int VoiceMessagesCount => MediaCounts[MediaType.VoiceMsg];
    public int VideoMessagesCount => MediaCounts[MediaType.VideoMsg];
    public TimeSpan VoiceMessagesTotalDuration { get; init; }
    public TimeSpan VideoMessagesTotalDuration { get; init; }
    public TimeSpan VoiceAndVideoMessagesDuration => VoiceMessagesTotalDuration + VideoMessagesTotalDuration;

    public int ReactionsReceivedCount { get; init; }
    public int EditedMessagesCount { get; init; }
    public int QuestionsCount { get; init; }

    public int CountOf(MediaType type) => type == MediaType.WebLink ? LinksCount : MediaCounts[type];

    public double? MeanMessageLength => TextMessagesCount > 0 ? (double)CharsCount / TextMessagesCount : null;

    /// <summary>Length in chars → count, over non-forwarded text messages.</summary>
    public Dictionary<int, int> MessageLengthHistogram { get; init; } = [];

    /// <summary>Counts every use, not distinct words.</summary>
    public Dictionary<int, int> WordLengthHistogram { get; init; } = [];

    /// <summary>In the display time zone, which every corpus is projected into at assembly.</summary>
    public int[] HourCounts { get; init; } = new int[HourWeekdayGrid.HourBins];

    /// <summary>Indexed by <see cref="DayOfWeek"/>.</summary>
    public int[] WeekdayCounts { get; init; } = new int[HourWeekdayGrid.WeekdayBins];

    /// <summary>Indexed by <see cref="HourWeekdayGrid.IndexOf"/>.</summary>
    public int[] HourWeekdayCounts { get; init; } = new int[HourWeekdayGrid.Cells];

    /// <summary>Ascending by date.</summary>
    public IReadOnlyList<ChatSummaryDailyCount> MessagesPerDay { get; init; } = [];

    /// <summary>Both days included.</summary>
    public int MessagesBetween(DateTime firstDay, DateTime lastDay)
    {
        int total = 0;
        foreach (var day in MessagesPerDay)
        {
            if (day.Date >= firstDay && day.Date <= lastDay)
                total += day.MessagesCount;
        }
        return total;
    }

    /// <summary>Ascending.</summary>
    public IReadOnlyList<ChatSummaryMonthlyActivity> MonthlyActivity { get; init; } = [];

    /// <summary>On the clock, as <see cref="MonthlyActivity"/>.</summary>
    public int MessagesIn(int year)
    {
        int total = 0;
        foreach (var month in MonthlyActivity)
        {
            if (month.Year == year)
                total += month.MessagesCount;
        }
        return total;
    }

    /// <summary>On the clock, as <see cref="MonthlyActivity"/>; only the years it holds, ascending.</summary>
    public Dictionary<int, int> MessagesByYear()
    {
        var byYear = new Dictionary<int, int>();
        foreach (var month in MonthlyActivity)
            byYear.Increment(month.Year, month.MessagesCount);
        return byYear;
    }

    public Dictionary<string, int> EmojiCounts { get; init; } = [];

    /// <summary>Deliberately uncapped: the global merge is exact.</summary>
    public Dictionary<string, int> WordCounts { get; init; } = [];

    /// <summary>Received on the messages.</summary>
    public Dictionary<string, int> ReactionCounts { get; init; } = [];

    protected ChatSummaryTotals()
    {
    }

    protected ChatSummaryTotals(IEnumerable<ChatSummaryTotals> sides)
    {
        ArgumentNullException.ThrowIfNull(sides);

        var messagesByDay = new Dictionary<DateTime, int>();
        var messagesByMonth = new Dictionary<(int Year, int Month), int>();
        var charsByMonth = new Dictionary<(int Year, int Month), long>();
        EmojiCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        WordCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        ReactionCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var side in sides)
        {
            MessagesCount += side.MessagesCount;
            TextMessagesCount += side.TextMessagesCount;
            WordsCount += side.WordsCount;
            CharsCount += side.CharsCount;
            LinesCount += side.LinesCount;
            ForwardedMessagesCount += side.ForwardedMessagesCount;
            MicroMessagesCount += side.MicroMessagesCount;
            LongMessagesCount += side.LongMessagesCount;

            MediaCounts += side.MediaCounts;
            TotalMediaSize += side.TotalMediaSize;
            LinksCount += side.LinksCount;

            AudioCallsCount += side.AudioCallsCount;
            VideoCallsCount += side.VideoCallsCount;
            CompletedCallsCount += side.CompletedCallsCount;
            MissedCallsCount += side.MissedCallsCount;
            DeclinedCallsCount += side.DeclinedCallsCount;
            AudioCallsDurationSeconds += side.AudioCallsDurationSeconds;
            VideoCallsDurationSeconds += side.VideoCallsDurationSeconds;
            TimedCallsCount += side.TimedCallsCount;

            VoiceMessagesTotalDuration += side.VoiceMessagesTotalDuration;
            VideoMessagesTotalDuration += side.VideoMessagesTotalDuration;

            ReactionsReceivedCount += side.ReactionsReceivedCount;
            EditedMessagesCount += side.EditedMessagesCount;
            QuestionsCount += side.QuestionsCount;

            MergeDistributionsOf(side);

            foreach (var day in side.MessagesPerDay)
                messagesByDay.Increment(day.Date, day.MessagesCount);

            foreach (var month in side.MonthlyActivity)
            {
                var key = (month.Year, month.Month);
                messagesByMonth.Increment(key, month.MessagesCount);
                charsByMonth.Increment(key, month.CharsCount);
            }
        }

        MessagesPerDay = ChatSummaryDailyCount.ListOf(messagesByDay);
        MonthlyActivity = ChatSummaryMonthlyActivity.ListOf(messagesByMonth, charsByMonth);
    }

    private void MergeDistributionsOf(ChatSummaryTotals side)
    {
        MergeInto(MessageLengthHistogram, side.MessageLengthHistogram);
        MergeInto(WordLengthHistogram, side.WordLengthHistogram);
        AddInto(HourCounts, side.HourCounts);
        AddInto(WeekdayCounts, side.WeekdayCounts);
        AddInto(HourWeekdayCounts, side.HourWeekdayCounts);
        MergeInto(EmojiCounts, side.EmojiCounts);
        MergeInto(WordCounts, side.WordCounts);
        MergeInto(ReactionCounts, side.ReactionCounts);
    }

    private static void MergeInto<TKey>(Dictionary<TKey, int> target, IReadOnlyDictionary<TKey, int> source)
        where TKey : notnull
    {
        foreach (var (key, count) in source)
            target.Increment(key, count);
    }

    private static void AddInto(int[] target, int[] source)
    {
        for (int i = 0; i < target.Length; i++)
            target[i] += source[i];
    }
}
