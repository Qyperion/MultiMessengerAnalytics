using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class MessagesSearchingTabComponent : StatisticsTabBase
{
    protected const int MessagesPageSize = StatisticsDisplayConstants.Messages.PageSize;

    protected MessageSearchState Search { get; } = new(MessagesPageSize, ContextTitle);

    protected MessageSearchTabsComponent? SearchTabs { get; set; }

    protected CallSearchOptions CallSearchOptions { get; set; } = new();

    protected SearchResults CallResults { get; } = new(MessagesPageSize);

    protected bool ShowsCallSearch => Statistics.HasCallsToSearch && !IsSavedMessages;

    /// <summary>None in the chat with oneself: there is no one else to choose.</summary>
    protected IReadOnlyList<SearchAuthor> SearchAuthors => GetOrCompute<IReadOnlyList<SearchAuthor>>(nameof(SearchAuthors), () =>
        IsSavedMessages ? [] : [.. Statistics.Users.Select(user => new SearchAuthor(user.Id, MemberDisplayName.Of(user)))]);

    protected IReadOnlyList<SearchTrendMember> TrendMembers => GetOrCompute<IReadOnlyList<SearchTrendMember>>(nameof(TrendMembers), () =>
        UsersStatistics.Select(user => new SearchTrendMember(ResolveMemberId(user), ResolveMemberName(user))).ToList());

    private readonly ReferenceCached<(IReadOnlyList<MessageViewModel> Hits, ShownPeriod Period), IReadOnlyList<MessageViewModel>> _trendMatches = new();

    /// <summary>The matches by month run over the period's months, as every chart of the tabs does; the list below holds
    /// those of its last night too.</summary>
    protected IReadOnlyList<MessageViewModel> TrendMatchesOf(IReadOnlyList<MessageViewModel> hits) => _trendMatches.Get(
        (hits, ShownPeriod),
        sources => sources.Hits.All(hit => HoldsMonthOf(sources.Period, hit)) ? sources.Hits : [.. sources.Hits.Where(hit => HoldsMonthOf(sources.Period, hit))]);

    private static bool HoldsMonthOf(ShownPeriod period, MessageViewModel hit) => period.HoldsADayOf(hit.Date.StartOfMonth());

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (Search.ResetFor(Statistics))
        {
            CallSearchOptions = new CallSearchOptions();
            CallResults.Clear();
        }
    }

    protected override void OnPageTabFlipped()
    {
        if (Search.ContextPanel.CloseIfOpen())
            _ = StateHasChangedSafeAsync();
    }

    protected void OnTrendMonthClicked(SearchedDays month) => SearchTabs?.RunTextWithin(month);

    protected void OnFinishCallMessagesSearch() => SearchTabs?.Run(CallResults, CallSearchOptions.ToCallMessagesSearchOptions());

    protected void ResetCallSearch()
    {
        CallSearchOptions = new CallSearchOptions();
        CallResults.Clear();
        Search.ContextPanel.Close();
    }

    protected void ShowCallContext(MessageViewModel message) => Search.ContextPanel.Open(CallResults, message);

    protected MessageViewModel ToView(MessageWithHighlightings hit) =>
        new(hit.Message, MemberNamesById.GetValueOrDefault(hit.Message.FromId, string.Empty), hit.TextSegments);

    private static string ContextTitle(MessageViewModel message)
    {
        var sent = ConversationLabels.Moment(message.Date);
        return string.IsNullOrEmpty(message.SenderName) ? sent : $"{message.SenderName} · {sent}";
    }
}
