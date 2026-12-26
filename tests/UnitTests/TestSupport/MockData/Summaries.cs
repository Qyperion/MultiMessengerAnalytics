using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

internal static class Summaries
{
    /// <summary>The analysis kept none of its per-message facts, so they are built again from its messages, as the
    /// analysis built them.</summary>
    public static ChatSummary Of(DialogAnalysisResult analysis, string ownerUserId) =>
        ChatSummaryBuilder.FromAnalysis(
            analysis, DialogAnalysisContext.Build(analysis.Messages, analysis.Users, analysis.Configuration), ownerUserId);

    public static ChatSummary Chat(
        string id,
        int messages = 0,
        DialogKind kind = DialogKind.Private,
        DateTime? first = null,
        DateTime? last = null) => new()
        {
            DialogId = id,
            DialogKind = kind,
            Name = id,
            LastMessageId = "last",
            SettingsHash = "hash",
            All = new ChatSummarySide { MessagesCount = messages },
            FirstMessageDate = first ?? new DateTime(2020, 1, 1),
            LastMessageDate = last ?? new DateTime(2024, 12, 31),
            CoveredLastMessageDate = last ?? new DateTime(2024, 12, 31),
        };

    /// <summary>Entries of one day add up; the first and the last messages are dated at noon.</summary>
    public static ChatSummary FromDays(string id, IEnumerable<(DateTime Day, int Count)> days, DialogKind kind = DialogKind.Private)
    {
        var perDay = days
            .GroupBy(day => day.Day)
            .Select(group => new ChatSummaryDailyCount { Date = group.Key, MessagesCount = group.Sum(day => day.Count) })
            .OrderBy(day => day.Date)
            .ToList();
        var monthly = perDay
            .GroupBy(day => (day.Date.Year, day.Date.Month))
            .Select(group => new ChatSummaryMonthlyActivity
            {
                Year = group.Key.Year,
                Month = group.Key.Month,
                MessagesCount = group.Sum(day => day.MessagesCount),
            })
            .ToList();
        var messages = perDay.Sum(day => day.MessagesCount);

        return Chat(id, messages, kind) with
        {
            All = new ChatSummarySide { MessagesCount = messages, MessagesPerDay = perDay, MonthlyActivity = monthly },
            FirstMessageDate = perDay.Count > 0 ? perDay[0].Date.AddHours(12) : default,
            LastMessageDate = perDay.Count > 0 ? perDay[^1].Date.AddHours(12) : default,
        };
    }

    /// <summary>The chat's messages all fall on the day of <paramref name="last"/>, its last message.</summary>
    public static ChatSummary LastActiveOn(ChatSummary summary, DateTime last) => summary with
    {
        LastMessageDate = last,
        CoveredLastMessageDate = last,
        All = summary.All with
        {
            MessagesPerDay = [new ChatSummaryDailyCount { Date = last.Date, MessagesCount = Math.Max(1, summary.All.MessagesCount) }],
        },
    };

    /// <summary>The merge with a one-message floor, so the small chats of a test stay in the rankings.</summary>
    public static GlobalAnalysisResult Result(params ChatSummary[] chats) =>
        new(chats, new GlobalStatisticsOptions { MinMessagesPerChat = 1 });
}
