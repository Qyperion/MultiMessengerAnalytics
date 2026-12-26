using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;
using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

/// <summary>An absent record still shows its card, as "—"; only a group, or a source without call durations, drops the
/// longest call card.</summary>
public class GlobalRecordsTabComponent : GlobalTabBase
{
    /// <summary>Captions leave out the chat: <paramref name="Chat"/> renders as a link ahead of them.</summary>
    protected sealed record RecordCard(
        string Title, Icon? Icon, string Value, string Caption, string? Preview = null, GlobalChatRef? Chat = null,
        bool ValueIsGlyph = false, string? Hint = null, string? ChatLead = null);

    private static string MergedStreakHint => MetricHelp.Hint(MetricKey.MergedStreak);

    private const string SingleChatStreakHint = "The longest run of consecutive days with messages inside a single chat.";

    protected string ChatName(GlobalChatRef chat) => View.NameOf(chat);

    protected GlobalRecordsView View => GetOrCompute(nameof(View), () => new GlobalRecordsView(Result, ShowCommonWords));

    protected bool HasAnyRecord => View.HasAnyRecord;

    protected string? LeftOutNote =>
        MissingNote(SourceData.Reactions | (CountsCalls ? SourceData.Calls | SourceData.CallDurations : SourceData.None));

    protected IReadOnlyList<RecordCard> Cards => GetOrCompute(nameof(Cards), BuildCards);

    private IReadOnlyList<RecordCard> BuildCards()
    {
        var records = View.Records;
        return
        [
            .. View.BiggestDayAllInOneChat is { } sameDay
                ? [BiggestDayAllInOneChatCard(sameDay)]
                : new[] { BiggestMergedDayCard(records.BiggestMergedDay), BiggestSingleChatDayCard(records.BiggestSingleChatDay) },
            LongestMessageCard(records.LongestMessage, IsGroup),
            .. HasCalls && Tells(SourceData.CallDurations) ? new[] { LongestCallCard(records.LongestCall) } : [],
            .. View.LongestStreakAllInOneChat is { } sameStreak
                ? [LongestStreakAllInOneChatCard(sameStreak)]
                : new[] { LongestMergedStreakCard(records.LongestMergedStreak), LongestSingleChatStreakCard(records.LongestSingleChatStreak) },
            .. Tells(SourceData.Reactions) ? new[] { MostReactedCard(records.MostReactedMessage) } : [],
            TopWordCard(View.TopWord),
            TopEmojiCard(records.TopEmoji),
            OldestChatCard(records.OldestChat),
            BusiestHourCard(records.BusiestHour),
        ];
    }

    private static RecordCard BiggestMergedDayCard(GlobalDayRecord? record)
    {
        var card = Absent("Biggest day (all chats)", Fas.CalendarDay);
        return record is null
            ? card
            : card with { Value = NumberFormat.Quantity(record.MessagesCount, "message"), Caption = DateFormat.Day(record.Date) };
    }

    private static RecordCard BiggestSingleChatDayCard(GlobalChatDayRecord? record)
    {
        var card = Absent("Biggest day (one chat)", Fas.CalendarWeek);
        return record is null
            ? card
            : card with
            {
                Value = NumberFormat.Quantity(record.MessagesCount, "message"),
                Caption = DateFormat.Day(record.Date),
                Chat = record.Chat,
            };
    }

    private static RecordCard BiggestDayAllInOneChatCard(GlobalChatDayRecord record) =>
        new("Biggest day", Fas.CalendarDay, NumberFormat.Quantity(record.MessagesCount, "message"), DateFormat.Day(record.Date),
            Chat: record.Chat, ChatLead: $"all chats {SameInOneChat}");

    private static RecordCard LongestMessageCard(GlobalLongestMessageRecord? record, bool isGroup)
    {
        var card = Absent("Longest message", Fas.AlignLeft);
        return record is null
            ? card
            : card with
            {
                Value = NumberFormat.Quantity(record.Chars, "char"),
                Caption = AuthorLabel(record.IsOwner, isGroup),
                Preview = record.TextPreview,
                Chat = record.Chat,
            };
    }

    private static RecordCard LongestCallCard(GlobalLongestCallRecord? record)
    {
        var card = Absent("Longest call", Fas.Phone);
        return record is null ? card : card with { Value = DurationFormat.FromSeconds(record.Seconds), Chat = record.Chat };
    }

    private static RecordCard LongestMergedStreakCard(GlobalStreakRecord? record)
    {
        var card = Absent("Longest streak (any chat)", Fas.Fire) with { Hint = MergedStreakHint };
        return record is null
            ? card
            : card with { Value = NumberFormat.Quantity(record.Days, "day"), Caption = RangeLabel(record.Start, record.End) };
    }

    private static RecordCard LongestSingleChatStreakCard(GlobalChatStreakRecord? record)
    {
        var card = Absent("Longest streak (one chat)", Fas.CommentDots) with { Hint = SingleChatStreakHint };
        return record is null
            ? card
            : card with
            {
                Value = NumberFormat.Quantity(record.Days, "day"),
                Caption = StreakRangeLabel(record.Start, record.End),
                Chat = record.Chat,
            };
    }

    private static RecordCard LongestStreakAllInOneChatCard(GlobalChatStreakRecord record) =>
        new("Longest streak", Fas.Fire, NumberFormat.Quantity(record.Days, "day"), StreakRangeLabel(record.Start, record.End),
            Chat: record.Chat, Hint: MergedStreakHint, ChatLead: $"any chat {SameInOneChat}");

    private const string SameInOneChat = "· the same in ";

    private static RecordCard MostReactedCard(GlobalMostReactedRecord? record)
    {
        var card = Absent("Most reacted message", Fas.Heart);
        return record is null
            ? card
            : card with
            {
                Value = NumberFormat.Quantity(record.ReactionsCount, "reaction"),
                Preview = record.TextPreview,
                Chat = record.Chat,
            };
    }

    private static RecordCard TopWordCard(GlobalTopTokenRecord? record)
    {
        var card = Absent("Top word", Fas.Comment);
        return record is null ? card : card with { Value = record.Token, Caption = TopWordLabel.Caption(record.Count) };
    }

    // The emoji itself stands in for the icon.
    private static RecordCard TopEmojiCard(GlobalTopTokenRecord? record)
    {
        var card = Absent("Top emoji", Fas.Smile);
        return record is null
            ? card
            : card with { Icon = null, Value = record.Token, Caption = TopEmojiLabel.Caption(record.Count), ValueIsGlyph = true };
    }

    private RecordCard OldestChatCard(GlobalOldestChatRecord? record)
    {
        var card = Absent("Oldest chat", Fas.Flag);
        return record is null ? card : card with { Value = $"since {DayLabel(record.FirstMessageDate)}", Chat = record.Chat };
    }

    private static RecordCard BusiestHourCard(GlobalBusiestHourRecord? record)
    {
        var card = Absent("Busiest hour", Fas.Clock);
        return record is null
            ? card
            : card with
            {
                Value = HourRange.Of(record.Hour),
                Caption = $"{NumberFormat.Quantity(record.MessagesCount, "message")} all-time",
            };
    }

    private static RecordCard Absent(string title, Icon icon) => new(title, icon, Placeholder.Missing, string.Empty);

    private static string AuthorLabel(bool? isOwner, bool isGroup) => isOwner switch
    {
        true => "me",
        false => isGroup ? "another member" : "them",
        null => string.Empty,
    };

    private static string StreakRangeLabel(DateTime? start, DateTime? end) =>
        start is { } from && end is { } to ? RangeLabel(from, to) : string.Empty;

    private static string RangeLabel(DateTime start, DateTime end) => PeriodLabel.DayRange(new TimePeriod(start, end));
}
