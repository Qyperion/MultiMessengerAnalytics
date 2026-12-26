using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models.Global;

public sealed class GlobalRecordsView(GlobalAnalysisResult result, bool showCommonWords)
{
    public GlobalAnalysisResult Result { get; } = result;

    private readonly GlobalChatNames _chatNames = new(result);

    public GlobalRecords Records => Result.Records;

    public GlobalTopTokenRecord? TopWord { get; } =
        result.Records.TopWords.WhereShown(showCommonWords, result.CommonWords, record => record.Token).FirstOrDefault();

    /// <summary>Every record comes of the chats with messages, and one of those is always the oldest.</summary>
    public bool HasAnyRecord => Records.OldestChat is not null;

    /// <summary>The same count on the same day means no other chat wrote that day.</summary>
    public GlobalChatDayRecord? BiggestDayAllInOneChat =>
        Records is { BiggestMergedDay: { } all, BiggestSingleChatDay: { } one }
        && all.MessagesCount == one.MessagesCount && all.Date == one.Date
            ? one
            : null;

    public GlobalChatStreakRecord? LongestStreakAllInOneChat =>
        Records is { LongestMergedStreak: { } any, LongestSingleChatStreak: { } one }
        && any.Days == one.Days && one.Start == any.Start && one.End == any.End
            ? one
            : null;

    public string NameOf(GlobalChatRef? chat) => chat is null ? Placeholder.Missing : _chatNames.Of(chat);
}
