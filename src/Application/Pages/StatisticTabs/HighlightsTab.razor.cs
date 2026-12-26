using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class HighlightsTabComponent : StatisticsTabBase
{
    /// <summary>Only a group's records are built on reply links.</summary>
    protected string? GroupRecordsNote => IsGroup ? ReplyLinksNote : null;

    protected HighlightsStatistics Highlights => Statistics.Highlights;

    protected ConversationTarget? FirstMessageTarget => GetOrCompute(nameof(FirstMessageTarget), () =>
        ContextReadingFrom(Highlights.FirstMessage?.MessageId, "First message"));
    protected ConversationTarget? BiggestDayTarget => GetOrCompute(nameof(BiggestDayTarget), () =>
        ContextReadingFrom(Highlights.BiggestDay?.FirstMessageId, "Biggest day"));
    protected ConversationTarget? LongestMessageTarget => GetOrCompute(nameof(LongestMessageTarget), () =>
        ContextAt(Highlights.LongestMessage?.MessageId, "Longest message"));
    protected ConversationTarget? LongestSessionTarget => GetOrCompute(nameof(LongestSessionTarget), () =>
        ContextReadingFrom(Highlights.LongestSession?.FirstMessageId, "Longest session"));
    protected ConversationTarget? MostReactedTarget => GetOrCompute(nameof(MostReactedTarget), () =>
        ContextAt(Highlights.MostReactedMessage?.MessageId, "Most reacted message"));
    protected ConversationTarget? LongestCallTarget => GetOrCompute(nameof(LongestCallTarget), () =>
        ContextAt(Highlights.LongestCall?.MessageId, "Longest call"));
    protected ConversationTarget? FollowUpRecordTarget => GetOrCompute(nameof(FollowUpRecordTarget), () =>
        ContextAt(FollowUpRecord?.FirstMessageId, "Most follow-ups in one turn"));

    protected RenderFragment? FirstMessageLink => ContextLink(FirstMessageTarget);
    protected RenderFragment? BiggestDayLink => ContextLink(BiggestDayTarget, "Read the day");
    protected RenderFragment? LongestMessageLink => ContextLink(LongestMessageTarget);
    protected RenderFragment? LongestSessionLink => ContextLink(LongestSessionTarget, "Read the session");
    protected RenderFragment? MostReactedLink => ContextLink(MostReactedTarget);
    protected RenderFragment? LongestCallLink => ContextLink(LongestCallTarget);
    protected RenderFragment? FollowUpRecordLink => ContextLink(FollowUpRecordTarget);

    protected KpiText FirstMessage => Highlights.FirstMessage is { } first
        ? new(
            DayLabel(first.Date),
            $"by {MemberDisplayName.Of(first.Username, first.UserId)} · {NumberFormat.Quantity(Highlights.CommunicationDays, "day")} "
            + ShownPeriod.InPeriodOr("of history"))
        : KpiText.Missing;

    protected KpiText BiggestDay => Highlights.BiggestDay is { } day
        ? new(NumberFormat.Quantity(day.MessagesCount, "message"), DateFormat.Day(day.Date))
        : KpiText.Missing;

    protected KpiText BusiestHour => Highlights.BusiestHour is { } busiest
        ? new(
            SharedHighlights.BusiestHour(busiest),
            NumberFormat.Quantity(busiest.MessagesCount, "message") + (IsGroup ? $" · prime time {PrimeTime(busiest.Hour)}" : string.Empty))
        : KpiText.Missing;

    private static string PrimeTime(int busiestHour) => UnbrokenRange.Of(HourRange.Between(busiestHour + 23, busiestHour + 2));

    protected KpiText BusiestWeekday => Highlights.BusiestWeekday is { } weekday
        ? new(WeekdayLabel.Full(weekday.Day), NumberFormat.Quantity(weekday.MessagesCount, "message"))
        : KpiText.Missing;

    protected KpiText? TopWord => SharedHighlights.TopWord(Highlights.TopWords.WhereShown(ShowCommonWords, CommonWords));

    protected KpiText LongestMessage => Highlights.LongestMessage is { } longest
        ? new(NumberFormat.Quantity(longest.Chars, "char"), AuthorAndDay(longest.Username, longest.UserId, longest.Date), longest.TextPreview)
        : KpiText.Missing;

    protected KpiText? TopEmoji => SharedHighlights.TopEmoji(Highlights.TopEmoji);

    protected KpiText LongestSession => Highlights.LongestSession is { } session
        ? new(NumberFormat.Quantity(session.MessagesCount, "message"), $"{FormatGap(session.Duration)} · {DayLabel(session.Start)}")
        : KpiText.Missing;

    /// <summary>Null, and the card left out, in the chat with oneself: a monologue is a run nobody answers, and there
    /// nobody ever does.</summary>
    protected KpiText? LongestMonologue => IsSavedMessages ? null
        : Highlights.LongestMonologueLength > 0
            ? new(NumberFormat.Quantity(Highlights.LongestMonologueLength, "message"), $"by {DisplayNameOf(Highlights.LongestMonologueUser)}")
            : KpiText.Missing;

    // Like a monologue, a follow-up waits for an answer nobody gives in the chat with oneself.
    private FollowUpRun? FollowUpRecord => IsSavedMessages ? null : Statistics.FollowUps.MostFollowUpRuns.FirstOrDefault();

    protected KpiText? MostFollowUps => FollowUpRecord is { } record
        ? new(NumberFormat.Quantity(record.FollowUpsCount, "follow-up"), $"in one turn by {ResolveUserName(record.UserId)} · {DayLabel(record.Start)}")
        : null;

    protected KpiText? LongestCall => Highlights.LongestCall is { } call && Tells(SourceData.Calls) && Tells(SourceData.CallDurations)
        ? new(
            DurationFormat.FromSeconds(call.Seconds),
            $"{ConversationLabels.CallName(call.Type, Tells(SourceData.CallKinds))} {AuthorAndDay(call.Username, call.UserId, call.Date)}")
        : null;

    protected KpiText LongestStreak => SharedHighlights.DaysOf(Highlights.LongestStreak);

    protected KpiText LongestSilence => SharedHighlights.DaysOf(Highlights.LongestSilence);

    protected KpiText? MostReacted => TellsReactions
        && Highlights.MostReactedMessage is { ReactionsCount: >= StatisticsDisplayConstants.Highlights.MinReactionsForMostReacted } reacted
        ? new(NumberFormat.Quantity(reacted.ReactionsCount, "reaction"), AuthorAndDay(reacted.Username, reacted.UserId, reacted.Date), reacted.TextPreview)
        : null;

    protected KpiText MostActiveMember => Highlights.MostActiveMember is { } member
        ? new(MemberDisplayName.Of(member.Username, member.UserId), NumberFormat.Quantity(member.MessagesCount, "message"))
        : KpiText.Missing;

    protected KpiText LiveliestDay => Highlights.LiveliestDay is { } liveliest
        ? new(
            DateFormat.Day(liveliest.Date),
            $"{NumberFormat.Quantity(liveliest.DistinctAuthors, "active member")} · {NumberFormat.Quantity(liveliest.MessagesCount, "message")}")
        : KpiText.Missing;

    private string AuthorAndDay(string username, string userId, DateTime sent) =>
        $"by {MemberDisplayName.Of(username, userId)} · {DayLabel(sent)}";

    protected KpiText? LatestPin => Statistics.Pins.Latest is { } pin
        ? new(
            DayLabel(pin.Date),
            string.Join(" · ", new[]
            {
                pin.ActorUserId is { } actorId ? $"by {ResolveMemberOrRosterName(actorId)}" : null,
                Statistics.Pins.PinsCount > 1 ? $"{NumberFormat.Quantity(Statistics.Pins.PinsCount, "pin")} in all" : null,
                PinnedMessage is null ? "the message is not in the loaded history" : null,
            }.OfType<string>()),
            PinnedMessage is { } pinned ? PinPreview(pinned) : null)
        : null;

    private Message? PinnedMessage => GetOrCompute(nameof(PinnedMessage), () => Statistics.Pins.Latest?.TargetIn(WholeHistory.Messages));

    protected ConversationTarget? PinTarget => GetOrCompute(nameof(PinTarget), () =>
        ConversationTarget.AtRecord(WholeHistory.Messages, PinnedMessage?.MessageId, "Pinned message"));

    protected RenderFragment? PinLink => MessageContextLinkComponent.For(
        this, PinTarget, MessageContextLinkComponent.ShowInChatText, WholeHistoryPanel);

    private static string PinPreview(Message target) =>
        TextPreview.Of(target.Text) is { Length: > 0 } text ? text : MediaTypeLabels.Singular(target.Media.Type);

    private bool ReadsWholeHistory => !ReferenceEquals(WholeHistory, Statistics);

    private GroupPresentationContext OnThisDayPresentation => GetOrCompute(nameof(OnThisDayPresentation), () =>
        ReadsWholeHistory ? new GroupPresentationContext(WholeHistory) : Presentation);

    /// <summary>Its own panel, since a slice's panel holds only the period's messages.</summary>
    protected ConversationPanel WholeHistoryPanel { get; } = new();

    protected ConversationSource WholeHistorySource => ReadsWholeHistory
        ? GetOrCompute(nameof(WholeHistorySource), () =>
            ConversationSource.Of(WholeHistory, GetUserColorMap(), OwnerId, withinPeriod: false, RosterNameById))
        : ContextSource;

    protected override void OnPageTabFlipped()
    {
        if (WholeHistoryPanel.CloseIfOpen())
            _ = StateHasChangedSafeAsync();
    }

    // A new analysis, a period slice too, opens on its own last active day.
    private readonly ReferenceCached<DialogAnalysisResult, DayPick> _picks = new();

    private DayPick Picked => _picks.Get(Statistics, _ => OnThisDayAnchor is { } anchor ? new(anchor.Month, anchor.Day) : new(1, 1));

    private sealed class DayPick(int month, int day)
    {
        public int Month { get; set; } = month;
        public int Day { get; set; } = day;
    }

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        WholeHistoryPanel.CloseOnScopeChange(Statistics);
    }

    private DateTime? OnThisDayAnchor => GetOrCompute(nameof(OnThisDayAnchor), () =>
        OnThisDay.LastActiveDay(Statistics.Messages, Statistics.Configuration.DayBoundary));

    protected bool HasOnThisDay => OnThisDayAnchor is not null;

    protected static IReadOnlyList<int> Months { get; } = [.. Enumerable.Range(1, 12)];

    protected static string MonthName(int month) => CalendarNames.Month(month);

    // A leap year, so 29 February can be picked.
    protected IReadOnlyList<int> DaysOfPickedMonth => [.. Enumerable.Range(1, DateTime.DaysInMonth(2000, PickedMonth))];

    protected int PickedMonth
    {
        get => Picked.Month;
        set
        {
            Picked.Month = value;
            Picked.Day = Math.Min(Picked.Day, DateTime.DaysInMonth(2000, value));
        }
    }

    protected int PickedDay
    {
        get => Picked.Day;
        set => Picked.Day = value;
    }

    protected string OnThisDayNote => OnThisDayAnchor is { } anchor
        ? $"What was written on {PickedDay.ToString(CultureInfo.InvariantCulture)} {MonthName(PickedMonth)}"
          + (ReadsWholeHistory ? " in the whole history before the period's" : " before the chat's")
          + $" last active day, {DateFormat.Day(anchor)}, newest first. The card opens on that day."
        : string.Empty;

    public sealed record OnThisDayLine(string Name, string Preview);

    public sealed record OnThisDayRow(int Year, string Day, int Messages, string? FirstUserId, string FirstName, IReadOnlyList<OnThisDayLine> Lines, ConversationTarget? Target);

    protected IReadOnlyList<OnThisDayRow> OnThisDayRows => GetOrCompute($"{nameof(OnThisDayRows)}:{PickedMonth}-{PickedDay}", () =>
        OnThisDayAnchor is { } anchor
            ? (IReadOnlyList<OnThisDayRow>)OnThisDay
                .Before(WholeHistory.Messages, Statistics.Configuration.DayBoundary, anchor, PickedMonth, PickedDay)
                .Select(year => new OnThisDayRow(
                    year.Day.Year,
                    DateFormat.Day(year.Day),
                    year.MessagesCount,
                    year.FirstRuns[0].First.FromId,
                    OnThisDayPresentation.ResolveUserName(year.FirstRuns[0].First.FromId),
                    year.FirstRuns.Select(run => new OnThisDayLine(RunAuthor(run), MessagePreview(run.First))).ToList(),
                    ConversationTarget.ReadingRecord(WholeHistory.Messages, year.FirstRuns[0].First.MessageId, "On this day")))
                .ToList()
            : []);

    private string RunAuthor(OnThisDayRun run) => run.AuthorsCount switch
    {
        1 => OnThisDayPresentation.ResolveUserName(run.First.FromId),
        _ when IsGroup => NumberFormat.Quantity(run.AuthorsCount, "member"),
        _ => "Both",
    };

    private string MessagePreview(Message message)
    {
        if (TextPreview.Of(message.Text) is { Length: > 0 } text)
            return text;
        if (message.Call.Type != CallType.None)
            return ConversationLabels.CallName(message.Call.Type, Tells(SourceData.CallKinds));
        return MediaTypeLabels.Singular(message.Media.Type);
    }

    public sealed record ChatEventRow(
        string Event, int Count, string First, string Last, string? TopActorUserId, string TopActor, string Details);

    protected IReadOnlyList<ChatEventRow> ChatEventRows => GetOrCompute(nameof(ChatEventRows), () =>
        (IReadOnlyList<ChatEventRow>)Statistics.ServiceEvents.ByKind
            .Select(summary => new ChatEventRow(
                ServiceEventText.NameOf(summary.Kind, summary.OtherName) ?? "Other",
                summary.Count,
                DayLabel(summary.First),
                DayLabel(summary.Last),
                summary.TopActorUserId,
                summary.TopActorUserId is { } actorId
                    ? $"{ResolveMemberOrRosterName(actorId)} · {NumberFormat.Integer(summary.TopActorCount)}"
                    : Placeholder.Missing,
                summary.Values.Count > 0 ? string.Join(", ", summary.Values.Select(value => ValueLabel(summary.Kind, value))) : Placeholder.Missing))
            .ToList());

    private static string ValueLabel(ServiceEventKind kind, string value) => kind switch
    {
        ServiceEventKind.AutoDeleteTimerChanged when int.TryParse(value, CultureInfo.InvariantCulture, out var seconds) =>
            seconds == 0 ? "off" : DurationFormat.FromSeconds(seconds),
        ServiceEventKind.Gift or ServiceEventKind.Payment => ServiceEventText.InWords(value),
        _ => value,
    };
}
