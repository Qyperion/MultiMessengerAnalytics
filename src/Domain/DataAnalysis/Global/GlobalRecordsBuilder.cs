using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>Every record ranks by one rule: the greatest value, a tie going to the earlier date where the record has one,
/// then to the chat listed first — over the canonical (kind, ordinal id) order, the ordinal chat tie-break.</summary>
internal static class GlobalRecordsBuilder
{
    public static GlobalRecords Build(IReadOnlyList<ChatSummary> populated, GlobalScope all)
    {
        return new GlobalRecords
        {
            BiggestMergedDay = BuildBiggestMergedDay(all),
            BiggestSingleChatDay = BuildBiggestSingleChatDay(populated),
            LongestMessage = BuildLongestMessage(populated),
            LongestCall = BuildLongestCall(populated),
            LongestMergedStreak = BuildLongestMergedStreak(all),
            LongestSingleChatStreak = BuildLongestSingleChatStreak(populated),
            MostReactedMessage = BuildMostReacted(populated),
            TopWords = BuildTopWords(all.WordCounts),
            TopEmoji = BuildTopToken(all.EmojiCounts),
            OldestChat = BuildOldestChat(populated),
            BusiestHour = BuildBusiestHour(all),
        };
    }

    // A stable sort, so a full tie keeps the order the candidates come in.
    private static TRecord? Top<TRecord>(
        IEnumerable<TRecord?> candidates, Func<TRecord, int> value, Func<TRecord, DateTime?>? date = null)
        where TRecord : class =>
        candidates.OfType<TRecord>().OrderByDescending(value).ThenBy(date ?? (_ => null)).FirstOrDefault();

    // The days run ascending and MaxBy keeps the first of equal ones, so a tie goes to the earliest.
    private static GlobalDayRecord? BuildBiggestMergedDay(GlobalScope all) =>
        all.MessagesPerDay.MaxBy(day => day.MessagesCount) is { } biggest
            ? new GlobalDayRecord { Date = biggest.Date, MessagesCount = biggest.MessagesCount }
            : null;

    private static GlobalChatDayRecord? BuildBiggestSingleChatDay(IReadOnlyList<ChatSummary> populated) =>
        Top(
            populated.Select(summary => summary is { BiggestDayMessagesCount: { } count, BiggestDayDate: { } date }
                ? new GlobalChatDayRecord { Chat = GlobalChatRef.Of(summary), Date = date, MessagesCount = count }
                : null),
            record => record.MessagesCount,
            record => record.Date);

    private static GlobalLongestMessageRecord? BuildLongestMessage(IReadOnlyList<ChatSummary> populated) =>
        Top(
            populated.Select(summary => summary.LongestMessageChars is { } chars
                ? new GlobalLongestMessageRecord
                {
                    Chat = GlobalChatRef.Of(summary),
                    Chars = chars,
                    TextPreview = summary.LongestMessagePreview ?? string.Empty,
                    IsOwner = summary.LongestMessageIsOwner,
                }
                : null),
            record => record.Chars);

    private static GlobalLongestCallRecord? BuildLongestCall(IReadOnlyList<ChatSummary> populated) =>
        Top(
            populated.Select(summary => summary.LongestCallSeconds is { } seconds
                ? new GlobalLongestCallRecord { Chat = GlobalChatRef.Of(summary), Seconds = seconds }
                : null),
            record => record.Seconds);

    // MaxBy keeps the first of equally long runs, so a tie goes to the earliest.
    private static GlobalStreakRecord? BuildLongestMergedStreak(GlobalScope all) =>
        DayRuns.Of([.. all.MessagesPerDay.Select(day => day.Date)]).MaxBy(run => run.PeriodDuration) is { } longest
            ? new GlobalStreakRecord { Days = longest.PeriodDuration, Start = longest.StartOfPeriod, End = longest.EndOfPeriod }
            : null;

    private static GlobalChatStreakRecord? BuildLongestSingleChatStreak(IReadOnlyList<ChatSummary> populated) =>
        Top(
            populated.Select(summary => summary.LongestStreakDays > 0
                ? new GlobalChatStreakRecord
                {
                    Chat = GlobalChatRef.Of(summary),
                    Days = summary.LongestStreakDays,
                    Start = summary.LongestStreakStart,
                    End = summary.LongestStreakEnd,
                }
                : null),
            record => record.Days,
            record => record.Start);

    private static GlobalMostReactedRecord? BuildMostReacted(IReadOnlyList<ChatSummary> populated) =>
        Top(
            populated.Select(summary => summary.MostReactedMessageReactions is { } reactions
                ? new GlobalMostReactedRecord
                {
                    Chat = GlobalChatRef.Of(summary),
                    ReactionsCount = reactions,
                    TextPreview = summary.MostReactedMessagePreview ?? string.Empty,
                }
                : null),
            record => record.ReactionsCount);

    private static IReadOnlyList<GlobalTopTokenRecord> BuildTopWords(IReadOnlyDictionary<string, int> counts) =>
        WordRanking.Rank(counts.Where(entry => entry.Key.Length >= StatisticsConstants.Words.DefaultMinWordLength))
            .Select(entry => new GlobalTopTokenRecord { Token = entry.Key, Count = entry.Value })
            .TakeKeepingCommonWords(1, record => record.Token);

    private static GlobalTopTokenRecord? BuildTopToken(IReadOnlyDictionary<string, int> counts) =>
        WordRanking.Rank(counts)
            .Select(entry => new GlobalTopTokenRecord { Token = entry.Key, Count = entry.Value })
            .FirstOrDefault();

    // MinBy keeps the first of equally old chats.
    private static GlobalOldestChatRecord? BuildOldestChat(IReadOnlyList<ChatSummary> populated) =>
        populated.MinBy(summary => summary.FirstMessageDate) is { } oldest
            ? new GlobalOldestChatRecord { Chat = GlobalChatRef.Of(oldest), FirstMessageDate = oldest.FirstMessageDate }
            : null;

    private static GlobalBusiestHourRecord? BuildBusiestHour(GlobalScope all)
    {
        if (all.MessagesCount == 0)
            return null;

        int hour = BusiestBin.Of(all.HourCounts);
        return new GlobalBusiestHourRecord { Hour = hour, MessagesCount = all.HourCounts[hour] };
    }
}
