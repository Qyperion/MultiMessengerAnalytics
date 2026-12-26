using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;

using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

[ProtoContract(SkipConstructor = true)]
public record CachedChatSummarySide
{
    [ProtoMember(1)] public int MessagesCount { get; set; }
    [ProtoMember(2)] public int TextMessagesCount { get; set; }
    [ProtoMember(3)] public int WordsCount { get; set; }
    [ProtoMember(4)] public long CharsCount { get; set; }
    [ProtoMember(5)] public int LinesCount { get; set; }
    [ProtoMember(6)] public int ForwardedMessagesCount { get; set; }
    [ProtoMember(7)] public int MicroMessagesCount { get; set; }
    [ProtoMember(8)] public int LongMessagesCount { get; set; }

    [ProtoMember(9)] public Dictionary<MediaType, int>? MediaCountsByType { get; set; }
    [ProtoMember(10)] public long TotalMediaSizeBytes { get; set; }
    [ProtoMember(11)] public int LinksCount { get; set; }

    [ProtoMember(12)] public int AudioCallsCount { get; set; }
    [ProtoMember(13)] public int VideoCallsCount { get; set; }
    [ProtoMember(14)] public int CompletedCallsCount { get; set; }
    [ProtoMember(15)] public int MissedCallsCount { get; set; }
    [ProtoMember(16)] public int DeclinedCallsCount { get; set; }
    [ProtoMember(17)] public long AudioCallsDurationSeconds { get; set; }
    [ProtoMember(18)] public long VideoCallsDurationSeconds { get; set; }
    [ProtoMember(19)] public int TimedCallsCount { get; set; }

    // Members 20 and 21 held the sizes of voice and video messages; their numbers stay taken.
    [ProtoMember(22)] public TimeSpan VoiceMessagesTotalDuration { get; set; }
    [ProtoMember(23)] public TimeSpan VideoMessagesTotalDuration { get; set; }

    [ProtoMember(24)] public int ReactionsReceivedCount { get; set; }
    [ProtoMember(25)] public int EditedMessagesCount { get; set; }
    [ProtoMember(26)] public int QuestionsCount { get; set; }

    // Protobuf omits empty collections, so these deserialize as null; ToSide restores them with ordinal comparers.
    [ProtoMember(27)] public List<CachedChatSummaryLanguageShare>? Languages { get; set; }
    [ProtoMember(28)] public Dictionary<int, int>? MessageLengthHistogram { get; set; }
    [ProtoMember(29)] public Dictionary<int, int>? WordLengthHistogram { get; set; }
    [ProtoMember(30)] public int[]? HourCounts { get; set; }
    [ProtoMember(31)] public int[]? WeekdayCounts { get; set; }
    [ProtoMember(32)] public int[]? HourWeekdayCounts { get; set; }
    [ProtoMember(33)] public List<CachedChatSummaryDailyCount>? MessagesPerDay { get; set; }
    [ProtoMember(34)] public List<CachedChatSummaryMonthlyActivity>? MonthlyActivity { get; set; }
    [ProtoMember(35)] public Dictionary<string, int>? EmojiCounts { get; set; }
    [ProtoMember(36)] public Dictionary<string, int>? WordCounts { get; set; }
    [ProtoMember(37)] public Dictionary<string, int>? ReactionCounts { get; set; }

    public static CachedChatSummarySide FromSide(ChatSummarySide side) => new CachedChatSummarySide
    {
        MessagesCount = side.MessagesCount,
        TextMessagesCount = side.TextMessagesCount,
        WordsCount = side.WordsCount,
        CharsCount = side.CharsCount,
        LinesCount = side.LinesCount,
        ForwardedMessagesCount = side.ForwardedMessagesCount,
        MicroMessagesCount = side.MicroMessagesCount,
        LongMessagesCount = side.LongMessagesCount,

        MediaCountsByType = new Dictionary<MediaType, int>(side.MediaCounts.ByType),
        TotalMediaSizeBytes = side.TotalMediaSize.Bytes,
        LinksCount = side.LinksCount,

        AudioCallsCount = side.AudioCallsCount,
        VideoCallsCount = side.VideoCallsCount,
        CompletedCallsCount = side.CompletedCallsCount,
        MissedCallsCount = side.MissedCallsCount,
        DeclinedCallsCount = side.DeclinedCallsCount,
        AudioCallsDurationSeconds = side.AudioCallsDurationSeconds,
        VideoCallsDurationSeconds = side.VideoCallsDurationSeconds,
        TimedCallsCount = side.TimedCallsCount,

        VoiceMessagesTotalDuration = side.VoiceMessagesTotalDuration,
        VideoMessagesTotalDuration = side.VideoMessagesTotalDuration,

        ReactionsReceivedCount = side.ReactionsReceivedCount,
        EditedMessagesCount = side.EditedMessagesCount,
        QuestionsCount = side.QuestionsCount,
    }.WithBreakdownsOf(side);

    private CachedChatSummarySide WithBreakdownsOf(ChatSummarySide side) => this with
    {
        Languages = side.Languages
            .Select(share => new CachedChatSummaryLanguageShare { Language = share.Language, Fraction = share.Fraction })
            .ToList(),
        MessageLengthHistogram = side.MessageLengthHistogram,
        WordLengthHistogram = side.WordLengthHistogram,
        HourCounts = side.HourCounts,
        WeekdayCounts = side.WeekdayCounts,
        HourWeekdayCounts = side.HourWeekdayCounts,
        MessagesPerDay = side.MessagesPerDay
            .Select(day => new CachedChatSummaryDailyCount { Date = day.Date, MessagesCount = day.MessagesCount })
            .ToList(),
        MonthlyActivity = side.MonthlyActivity
            .Select(month => new CachedChatSummaryMonthlyActivity
            {
                Year = month.Year,
                Month = month.Month,
                MessagesCount = month.MessagesCount,
                CharsCount = month.CharsCount,
            })
            .ToList(),
        EmojiCounts = side.EmojiCounts,
        WordCounts = side.WordCounts,
        ReactionCounts = side.ReactionCounts,
    };

    public ChatSummarySide ToSide() => WithBreakdowns(new ChatSummarySide
    {
        MessagesCount = MessagesCount,
        TextMessagesCount = TextMessagesCount,
        WordsCount = WordsCount,
        CharsCount = CharsCount,
        LinesCount = LinesCount,
        ForwardedMessagesCount = ForwardedMessagesCount,
        MicroMessagesCount = MicroMessagesCount,
        LongMessagesCount = LongMessagesCount,

        MediaCounts = MediaCounts.Of(MediaCountsByType),
        TotalMediaSize = new ByteSize(TotalMediaSizeBytes),
        LinksCount = LinksCount,

        AudioCallsCount = AudioCallsCount,
        VideoCallsCount = VideoCallsCount,
        CompletedCallsCount = CompletedCallsCount,
        MissedCallsCount = MissedCallsCount,
        DeclinedCallsCount = DeclinedCallsCount,
        AudioCallsDurationSeconds = AudioCallsDurationSeconds,
        VideoCallsDurationSeconds = VideoCallsDurationSeconds,
        TimedCallsCount = TimedCallsCount,

        VoiceMessagesTotalDuration = VoiceMessagesTotalDuration,
        VideoMessagesTotalDuration = VideoMessagesTotalDuration,

        ReactionsReceivedCount = ReactionsReceivedCount,
        EditedMessagesCount = EditedMessagesCount,
        QuestionsCount = QuestionsCount,
    });

    private ChatSummarySide WithBreakdowns(ChatSummarySide counters) => counters with
    {
        Languages = Languages
            ?.Select(share => new DetectedLang(share.Language, share.Fraction))
            .ToList() ?? [],
        MessageLengthHistogram = MessageLengthHistogram ?? [],
        WordLengthHistogram = WordLengthHistogram ?? [],
        HourCounts = HourCounts ?? new int[HourWeekdayGrid.HourBins],
        WeekdayCounts = WeekdayCounts ?? new int[HourWeekdayGrid.WeekdayBins],
        HourWeekdayCounts = HourWeekdayCounts ?? new int[HourWeekdayGrid.Cells],
        MessagesPerDay = MessagesPerDay
            ?.Select(day => new ChatSummaryDailyCount { Date = day.Date, MessagesCount = day.MessagesCount })
            .ToList() ?? [],
        MonthlyActivity = MonthlyActivity
            ?.Select(month => new ChatSummaryMonthlyActivity
            {
                Year = month.Year,
                Month = month.Month,
                MessagesCount = month.MessagesCount,
                CharsCount = month.CharsCount,
            })
            .ToList() ?? [],
        EmojiCounts = OrdinalCopy(EmojiCounts),
        WordCounts = OrdinalCopy(WordCounts),
        ReactionCounts = OrdinalCopy(ReactionCounts),
    };

    private static Dictionary<string, int> OrdinalCopy(Dictionary<string, int>? source) =>
        source is null ? new(StringComparer.Ordinal) : new(source, StringComparer.Ordinal);
}
