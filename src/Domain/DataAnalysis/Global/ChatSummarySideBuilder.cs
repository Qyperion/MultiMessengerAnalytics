using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>Accumulators follow the per-dialog pages' semantics exactly, so the numbers reconcile.</summary>
internal static class ChatSummarySideBuilder
{
    /// <param name="sideFacts">Of the side's messages, in the order they were written.</param>
    /// <param name="lengths">Of the side's text messages, as its counts read them.</param>
    public static ChatSummarySide Build(
        IReadOnlyList<UserMessagesStatistics> sideStats,
        IReadOnlyList<MessageFacts> sideFacts,
        LengthHistograms lengths,
        List<DetectedLang> languages,
        DayBoundary dayBoundary)
    {
        var cache = MessagesCache.FromTextFacts(sideFacts.Where(fact => fact.IsText).ToList());
        var text = TextAccumulators.Of(cache.TextFacts);
        var timeline = TimelineAccumulators.Of(sideFacts, dayBoundary);
        var clock = ClockCounts.Of(sideStats);

        return SumModuleCounters(sideStats) with
        {
            Languages = languages,
            MessageLengthHistogram = new Dictionary<int, int>(lengths.MessageLengths),
            WordLengthHistogram = new Dictionary<int, int>(lengths.WordLengths),
            HourCounts = clock.HourCounts,
            WeekdayCounts = clock.WeekdayCounts,
            HourWeekdayCounts = clock.HourWeekdayCounts,
            MessagesPerDay = ChatSummaryDailyCount.ListOf(timeline.MessagesPerDay),
            MonthlyActivity = ChatSummaryMonthlyActivity.ListOf(timeline.MessagesPerMonth, text.CharsPerMonth),
            EmojiCounts = text.EmojiCounts,
            WordCounts = new Dictionary<string, int>(cache.WordCounts, StringComparer.Ordinal),
            ReactionCounts = timeline.ReactionCounts,
        };
    }

    private static ChatSummarySide SumModuleCounters(IReadOnlyList<UserMessagesStatistics> sideStats) => new()
    {
        MessagesCount = sideStats.Sum(stats => stats.CountStatistics.MessagesCount),
        TextMessagesCount = sideStats.Sum(stats => stats.CountStatistics.TextMessagesCount),
        WordsCount = sideStats.Sum(stats => stats.CountStatistics.WordsCount),
        CharsCount = sideStats.Sum(stats => stats.CountStatistics.CharsCount),
        LinesCount = sideStats.Sum(stats => stats.CountStatistics.LinesCount),
        ForwardedMessagesCount = sideStats.Sum(stats => stats.CountStatistics.ForwardedMessagesCount),
        MicroMessagesCount = sideStats.Sum(stats => stats.CountStatistics.MicroMessagesCount),
        LongMessagesCount = sideStats.Sum(stats => stats.CountStatistics.LongMessagesCount),

        MediaCounts = MediaCounts.Sum(sideStats.Select(stats => stats.MediaStatistics.Counts)),
        TotalMediaSize = new ByteSize(sideStats.Sum(stats => stats.MediaStatistics.TotalMediaSize.Bytes)),
        LinksCount = sideStats.Sum(stats => stats.MediaStatistics.LinksCount),

        AudioCallsCount = sideStats.Sum(stats => stats.CallStatistics.AudioCallsCount),
        VideoCallsCount = sideStats.Sum(stats => stats.CallStatistics.VideoCallsCount),
        CompletedCallsCount = sideStats.Sum(stats => stats.CallStatistics.CompletedCallsCount),
        MissedCallsCount = sideStats.Sum(stats => stats.CallStatistics.MissedCallsCount),
        DeclinedCallsCount = sideStats.Sum(stats => stats.CallStatistics.DeclinedCallsCount),
        AudioCallsDurationSeconds = sideStats.Sum(stats => stats.CallStatistics.AudioCallsDurationSeconds),
        VideoCallsDurationSeconds = sideStats.Sum(stats => stats.CallStatistics.VideoCallsDurationSeconds),
        TimedCallsCount = sideStats.Sum(stats => stats.CallStatistics.TimedCallsCount),

        VoiceMessagesTotalDuration = TimeSpan.FromTicks(sideStats.Sum(stats => stats.VoiceMessageAnalysis.VoiceMessagesTotalDuration.Ticks)),
        VideoMessagesTotalDuration = TimeSpan.FromTicks(sideStats.Sum(stats => stats.VoiceMessageAnalysis.VideoMessagesTotalDuration.Ticks)),

        ReactionsReceivedCount = sideStats.Sum(stats => stats.ReactionStatistics?.TotalReactions ?? 0),
        EditedMessagesCount = sideStats.Sum(stats => stats.EditStatistics?.EditedMessagesCount ?? 0),
        QuestionsCount = sideStats.Sum(stats => stats.QuestionStatistics.QuestionsCount),
    };

    private sealed record TextAccumulators(
        Dictionary<string, int> EmojiCounts,
        Dictionary<(int Year, int Month), long> CharsPerMonth)
    {
        public static TextAccumulators Of(IReadOnlyList<MessageFacts> textFacts)
        {
            var emojiCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var charsPerMonth = new Dictionary<(int Year, int Month), long>();
            foreach (var fact in textFacts)
            {
                charsPerMonth.Increment((fact.Message.Date.Year, fact.Message.Date.Month), fact.TextLength);

                foreach (var emoji in fact.EmojisWithoutLinks)
                    emojiCounts.Increment(emoji);
            }
            return new(emojiCounts, charsPerMonth);
        }
    }

    private sealed record TimelineAccumulators(
        Dictionary<DateTime, int> MessagesPerDay,
        Dictionary<(int Year, int Month), int> MessagesPerMonth,
        Dictionary<string, int> ReactionCounts)
    {
        public static TimelineAccumulators Of(IReadOnlyList<MessageFacts> facts, DayBoundary dayBoundary)
        {
            var perDay = new Dictionary<DateTime, int>();
            var perMonth = new Dictionary<(int Year, int Month), int>();
            var reactionCounts = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (var fact in facts)
            {
                var message = fact.Message;
                perDay.Increment(dayBoundary.DayOf(message.Date));

                perMonth.Increment((message.Date.Year, message.Date.Month));

                if (message.Reactions is not { Count: > 0 })
                    continue;
                foreach (var reaction in message.Reactions)
                    reactionCounts.Increment(reaction.Emoji, reaction.Count);
            }

            return new(perDay, perMonth, reactionCounts);
        }
    }

    /// <summary>The side's members' hour and weekday counts, as their pages show them; a member's grids list the
    /// weekdays from Sunday and, within a weekday, the hours from midnight, the layout of <see cref="HourWeekdayGrid"/>.</summary>
    private sealed record ClockCounts(int[] HourCounts, int[] WeekdayCounts, int[] HourWeekdayCounts)
    {
        public static ClockCounts Of(IReadOnlyList<UserMessagesStatistics> sideStats)
        {
            var clock = new ClockCounts(
                new int[HourWeekdayGrid.HourBins], new int[HourWeekdayGrid.WeekdayBins], new int[HourWeekdayGrid.Cells]);
            foreach (var dates in sideStats.Select(stats => stats.DateStatistics))
            {
                AddInto(clock.HourCounts, dates.GroupedByHours.Select(stat => stat.MessagesCount));
                AddInto(clock.WeekdayCounts, dates.GroupedByDays);
                AddInto(clock.HourWeekdayCounts, dates.GroupedByDaysAndHours.Select(stat => stat.MessagesCount));
            }
            return clock;
        }

        // A scope without messages has empty groupings, which add nothing.
        private static void AddInto(int[] totals, IEnumerable<int> counts)
        {
            int index = 0;
            foreach (var count in counts)
                totals[index++] += count;
        }
    }
}
