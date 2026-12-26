using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Models.Wrapped.WrappedSlideKind;
using static MultiMessengerAnalytics.Application.Navigation.DialogStatTabKeys;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public sealed record WrappedLink(string Href, string Label);

/// <param name="simpleRow">The statistics page's row in the simple view, whose names the details take; null in the full
/// view.</param>
/// <param name="receiver">The deck that shows the conversation panel; re-renders after a read link opens it.</param>
public sealed class WrappedDeckLinks(
    string dialogId,
    IReadOnlyList<StatTabDefinition> visibleTabs,
    StatTabRow? simpleRow,
    int year,
    IReadOnlyCollection<Message> yearMessages,
    IHandleEvent? receiver,
    Action<ConversationTarget> openConversation)
{
    private readonly StatTabLinks _yearTabs = new(dialogId, visibleTabs, AnalysisPeriod.OfYear(year), simpleRow);
    private readonly StatTabLinks _historyTabs = new(dialogId, visibleTabs, AnalysisPeriod.AllTime, simpleRow);

    public required string StatisticsHref { get; init; }

    public WrappedLink? OtherYear { get; init; }

    public EventCallback Replay { get; init; }

    public WrappedLink? DetailsOf(WrappedSlideKind kind)
    {
        if (DetailsTabOf(kind) is not (var tabKey, var subTabKey, var ofTheYear))
            return null;

        var link = (ofTheYear ? _yearTabs : _historyTabs).To(tabKey, subTabKey);
        if (link is null)
            return null;

        string?[] parts = [link.TabTitle, link.Title, ofTheYear ? year.ToString(CultureInfo.InvariantCulture) : null];
        return new WrappedLink(link.Url, string.Join(" · ", parts.OfType<string>()));
    }

    /// <summary>Slides that set the year against the others open their tab on all time.</summary>
    public static (string TabKey, string? SubTabKey, bool OfTheYear)? DetailsTabOf(WrappedSlideKind kind) => kind switch
    {
        // The kind, not the podium component of this namespace.
        BetweenYou or WrappedSlideKind.Podium or YourPlace => (OverviewTabKey, null, true),
        Shape or GroupYear => (TrendsTabKey, VolumeTrendsTabKey, true),
        YearVsLast or WordsOfTheYears or Milestones => (TrendsTabKey, YearOverYearTabKey, false),
        BiggestDay or GroupBiggestDay or MessageOfTheYear => (HighlightsTabKey, null, true),
        LateNight or WhenGroupTalks => (TimeTabKey, DateStatisticsTabKey, true),
        GroupWord or YourWords => (TextTabKey, WordsTabKey, true),
        WhoYouTalkedWith => (EngagementTabKey, RepliesTabKey, true),
        WhenYouTalk => (ConversationsTabKey, SynchronyTabKey, true),
        WhoLeads => (ConversationsTabKey, KillerReviverTabKey, true),
        RepliesFaster => (EngagementTabKey, RepliesTabKey, true),
        GoodMorning => (TimeTabKey, DayStartersTabKey, true),
        Reactions => (EngagementTabKey, ReactionStatsTabKey, true),
        Words => (TextTabKey, WordComparisonTabKey, true),
        CornerOfTheInternet => (MediaTabKey, MediaStatisticsTabKey, true),
        Calls => (CallsTabKey, null, true),
        _ => null,
    };

    public EventCallback ReadFrom(string messageId, string heading) =>
        Open(ConversationTarget.ReadingRecord(yearMessages, messageId, heading));

    public EventCallback ShowAt(string messageId, string heading) =>
        Open(ConversationTarget.AtRecord(yearMessages, messageId, heading));

    private EventCallback Open(ConversationTarget? target) =>
        target is null ? default : new EventCallback(receiver, () => openConversation(target));
}
