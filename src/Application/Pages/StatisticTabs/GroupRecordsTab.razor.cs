using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <summary>An absent record shows "—", not hidden; only Early bird and Night owl, which name a habit, drop.</summary>
public class GroupRecordsTabComponent : StatisticsTabBase
{
    private GroupRecordsStatistics Records => Statistics.GroupRecords;

    [Parameter] public EventCallback<ConversationTarget> OnShowContext { get; set; }

    protected ConversationTarget? MostRepliedTarget => GetOrCompute(nameof(MostRepliedTarget), () =>
        ContextAt(Records.MostRepliedToMessage?.MessageId, "Most replied-to message"));
    protected ConversationTarget? LongestThreadTarget => GetOrCompute(nameof(LongestThreadTarget), () =>
        ContextReadingFrom(Records.LongestThread?.StarterMessageId, "Longest thread"));

    protected RenderFragment? MostRepliedLink => HighlightsLink(MostRepliedTarget, MessageContextLinkComponent.ShowInChatText);
    protected RenderFragment? LongestThreadLink => HighlightsLink(LongestThreadTarget, "Read the thread");

    /// <summary>Opens the panel of the Highlights tab this one is part of.</summary>
    private RenderFragment? HighlightsLink(ConversationTarget? target, string text) =>
        OnShowContext.HasDelegate ? MessageContextLinkComponent.For(this, target, text, OnShowContext.InvokeAsync) : null;

    protected KpiText FastestReplier => Records.FastestReplier is { } replier
        ? new(
            MemberDisplayName.Of(replier.Username, replier.UserId),
            $"median {DurationFormat.FromMinutes(replier.MedianResponseTimeMinutes)} · {NumberFormat.Quantity(replier.ReplyCount, "reply", "replies")}")
        : KpiText.Missing;

    protected KpiText MostMentioned => Records.MostMentioned is { } mentioned
        ? new(MemberDisplayName.Of(mentioned.Username, mentioned.UserId), $"{NumberFormat.Quantity(mentioned.MentionsReceived, "mention")} received")
        : KpiText.Missing;

    protected static string EarlyBirdHint =>
        "The member whose messages fall earliest in the day on average, among members with at least " +
        $"{StatisticsConstants.GroupRecords.MinMessagesForTimeRecord} messages — shown only when that average is before " +
        $"{DateFormat.Time(StatisticsConstants.GroupRecords.EarlyBirdBefore)}.";

    protected static string NightOwlHint =>
        "The member whose messages fall latest in the day on average, among members with at least " +
        $"{StatisticsConstants.GroupRecords.MinMessagesForTimeRecord} messages — shown only when that average is " +
        $"{DateFormat.Time(StatisticsConstants.GroupRecords.NightOwlFrom)} or later, past midnight included.";

    protected KpiText? EarlyBird => AverageTimeOf(Records.EarlyBird);

    protected KpiText? NightOwl => AverageTimeOf(Records.NightOwl);

    private static KpiText? AverageTimeOf(TimeOfDayRecord? record) => record is { } member
        ? new(MemberDisplayName.Of(member.Username, member.UserId), $"average {DateFormat.Time(member.MeanTimeOfDay)}")
        : null;

    protected KpiText MostReplied => Records.MostRepliedToMessage is { } replied
        ? new(
            NumberFormat.Quantity(replied.ReplyCount, "reply", "replies"),
            $"by {MemberDisplayName.Of(replied.Username, replied.UserId)} · {DayLabel(replied.Date)}",
            replied.TextPreview)
        : KpiText.Missing;

    protected KpiText LongestThread => Records.LongestThread is { } thread
        ? new(
            NumberFormat.Quantity(thread.Length, "message"),
            $"{NumberFormat.Quantity(thread.DistinctParticipants, "person", "people")} · started by {MemberDisplayName.Of(thread.StarterUsername, thread.StarterUserId)} · {DayLabel(thread.StartDate)}",
            thread.StarterPreview)
        : KpiText.Missing;

    protected KpiText BiggestSession => Records.BiggestSession is { } session
        ? new(NumberFormat.Quantity(session.DistinctSpeakers, "speaker"), $"{DayLabel(session.Start)} · {NumberFormat.Quantity(session.MessagesCount, "message")}")
        : KpiText.Missing;
}
