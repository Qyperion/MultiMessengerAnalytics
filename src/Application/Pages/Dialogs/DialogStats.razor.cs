using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Components.Layout;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Pages.Dialogs;

public class DialogStatsComponent : ConversationStatsPageBase
{
    // Route-bound: every @page template declares the segment.
    [Parameter]
    public string DialogId { get; set; } = default!;

    protected override string ConversationId => DialogId;

    // A private dialog's and a group's key is the raw id.
    protected override DialogId ResidencyKey => DialogId;

    protected override string StatisticsRoute => AppRoutes.DialogStatistics(DialogId);

    protected override string LoadingRoute => AppRoutes.DialogLoading(DialogId);

    [Inject]
    protected PeriodSliceService PeriodSliceService { get; set; } = default!;

    [Inject]
    protected UserClaimsWriter ClaimsWriter { get; set; } = default!;

    /// <summary>Header, tabs, picker and colors follow the whole history in any <see cref="Period"/>.</summary>
    protected DialogAnalysisResult? FullStatistics => AppState.Residency.GetStatistics(DialogId);

    protected override bool HasStatistics => FullStatistics is not null;

    protected string? HighlightedMemberId { get; set; }

    protected MemberSearchSummary? MemberSearchSummaryFor(DialogAnalysisResult statistics) =>
        MemberSearchSummary.Of(statistics, Period, HighlightedMemberId, MemberProfileLinksFor(statistics));

    private readonly ReferenceCached<DialogAnalysisResult, MemberColors> _memberColors = new();

    /// <summary>In a period, the colors the whole history gives. Rebuilt only for a new analysis reference: a fresh
    /// map per render would re-render every subscriber of the cascade.</summary>
    protected MemberColors MemberColorsFor(DialogAnalysisResult statistics) =>
        _memberColors.Get(statistics, shown => new MemberColors(shown, BuildColorMap(shown)));

    private IReadOnlyDictionary<string, string> BuildColorMap(DialogAnalysisResult statistics)
    {
        var presentation = new GroupPresentationContext(statistics);
        return FullStatistics is { } history && !ReferenceEquals(history, statistics)
            ? presentation.UserColorMapKeeping(new GroupPresentationContext(history).UserColorMap)
            : presentation.UserColorMap;
    }

    protected IReadOnlyList<MemberOption> MemberPickerOptions => FullStatistics is { } history
        ? MemberOptionsOf(history)
        : [];

    private static IReadOnlyList<MemberOption> MemberOptionsOf(DialogAnalysisResult statistics) =>
        new GroupPresentationContext(statistics).RankedMembers(nameof(MemberOptionsOf), member =>
            new MemberOption(GroupPresentationContext.ResolveMemberId(member.Statistics), member.Name));

    protected override bool IsEmptyConversation => AppState.Residency.IsEmptyConversation(DialogId);

    protected string EmptyConversationText => AppState.Residency.GetEmptyConversationKind(DialogId) == EmptyConversationKind.ServiceLinesOnly
        ? $"No one has written in this {(IsGroup ? "group" : "chat")} yet: it holds only lines of the service, such as a pin or a new " +
          "photo, so there is nothing to analyze."
        : "This conversation has no messages yet, so there are no statistics to show.";

    // An empty conversation has no analysis to tell its kind, so the list's does.
    protected bool IsGroup => FullStatistics is { } history
        ? history.DialogKind == DialogKind.Group
        : Conversation?.Kind == ConversationKind.Group;

    // Telegram gives no roster for a group the account can no longer see into, nor does a provider without member lists.
    protected GroupHeadcount? Headcount => FullStatistics is { } history && IsGroup
        ? GroupHeadcount.Of(
            history,
            AppState.Services.Tells(ProviderData.Roster) ? AppState.Residency.GetChatRoster(history.TargetDialogId) : null)
        : null;

    protected override ConversationHeaderFacts HeaderFacts => ConversationHeaderFacts.OfChat(FullStatistics, ShownStatistics, Headcount, Today);

    /// <summary>A private chat's title names its two people: the account's own avatar stands on its side of the
    /// partner's. An analysis that counts neither as the account's has one avatar, as a group has.</summary>
    protected OwnerAvatarPlace OwnerAvatar =>
        IsGroup || IsSavedMessages || FullStatistics?.Users is not [var first, var second, ..] || OwnerUserId is not { } ownerId
            ? OwnerAvatarPlace.None
            : first.Id == ownerId ? OwnerAvatarPlace.First
            : second.Id == ownerId ? OwnerAvatarPlace.Second
            : OwnerAvatarPlace.None;

    // Never cached: a list refresh replaces the conversation arrays, and a late photo still has to land.
    protected ConversationDescriptor? Conversation =>
        AppState.AllConversations.FirstOrDefault(conversation => conversation.Id == DialogId);

    protected bool IsSavedMessages => FullStatistics is { } history
        ? SavedMessages.Is(history, OwnerUserId)
        : Conversation is { } conversation && SavedMessages.Is(conversation, OwnerUserId);

    private string? OwnerUserId => AppState.OwnerUserId;

    // A year of "you and them" needs a you: an export counting no author as the user's has none.
    protected bool OffersWrapped => FullStatistics is not null && !IsSavedMessages && OwnerUserId is not null;

    // The export writes the analysis's messages: a conversation without one has nothing to save.
    protected DialogAnalysisResult? ExportedHistory => FullStatistics;

    // A private chat's analysis name is empty for a name-less partner, so the descriptor's title is used.
    protected string? FallbackTitle => FullStatistics is { DialogKind: DialogKind.Group } group
        ? group.TargetDialogName
        : IsSavedMessages ? AppState.Services.OwnChatName : Conversation?.DisplayTitle;

    protected string ExportDialogName => FallbackTitle ?? "Unknown";

    private readonly ReferenceCached<(DialogAnalysisResult? History, bool ShowDebug), IReadOnlyList<StatTabDefinition>> _visibleStatTabs = new();

    /// <summary>One tree for the strips, the address and the links between tabs.</summary>
    protected override IReadOnlyList<StatTabDefinition> VisibleStatTabs => _visibleStatTabs.Get(
        (FullStatistics, AppState.Settings.HasFlag(UserSettings.ShowDebugTab)),
        sources => DialogStatTabs.VisibleFor(sources.History, OwnerUserId, sources.ShowDebug));

    private readonly Dictionary<string, string> _requestedSubTabKeys = [];

    protected string? ActiveSubTabKey(StatTabDefinition tab)
    {
        var requestedSubTabKey = _requestedSubTabKeys.GetValueOrDefault(tab.Key);
        return IsSimpleView
            ? SimpleRow.SubTabKeyOf(tab, requestedSubTabKey)
            : StatTabUrlState.ResolveSubTabKey(tab, requestedSubTabKey);
    }

    protected override IReadOnlyList<StatTabPick> SimpleViewTabs => DialogStatTabs.SimpleView;

    // A group opened without a sub-tab of its own opens a different one in each view: the shown one is kept.
    protected override void KeepShownTabAcrossViews()
    {
        if (ActiveSubTabKey(ActiveTab) is { } shownSubTabKey)
            _requestedSubTabKeys[ActiveTabKey] = shownSubTabKey;

        SyncUrlState();
    }

    protected override void RequestSubTab(string tabKey, string subTabKey) => _requestedSubTabKeys[tabKey] = subTabKey;

    /// <summary>The addresses carry the period, as the links between tabs do.</summary>
    protected IReadOnlyList<PageTabLink> PageTabsFor(DialogAnalysisResult statistics)
    {
        var links = TabLinksFor(statistics);
        return PageTabsOf(links.Tree, links.UrlOf);
    }

    protected EventCallback<string> SubTabChanged(StatTabDefinition parent) =>
        new(SilentEventReceiver.Instance, (Action<string>)(key => OnSubTabChanged(parent, key)));

    /// <summary>The view and a guest are in it too: AntDesign measures a strip's overflow only when the strip first renders,
    /// and does not open a tab added in the render that asks for it.</summary>
    protected (string DialogId, AnalysisPeriod Period, bool IsSimpleView, string? GuestKey) TabsKey =>
        (DialogId, Period, IsSimpleView, GuestPaneKey);

    protected void OnSubTabChanged(StatTabDefinition parent, string key)
    {
        if (key == ActiveSubTabKey(parent))
            return;

        _requestedSubTabKeys[parent.Key] = key;
        if (parent.Key != ActiveTabKey)
            return;

        TabFlips.Notify();
        SyncUrlState();
    }

    protected override (string TabKey, string? SubTabKey) ShownTab => (ActiveTabKey, ActiveSubTabKey(ActiveTab));

    protected override void ApplyUrlState(StatTabUrlState state)
    {
        base.ApplyUrlState(state);
        if (state is { TabKey: { } tabKey, SubTabKey: { } subTabKey })
            _requestedSubTabKeys[tabKey] = subTabKey;

        // An address without a member keeps the last one.
        if (state.MemberId is { } memberId)
            ProfileMemberId = memberId;

        Period = state.Period;
        StartSliceIfNeeded();
    }

    protected override string UrlStateQuery
    {
        get
        {
            var tab = ActiveTab;
            var subTabKey = ActiveSubTabKey(tab);
            var memberId = tab.Key == DialogStatTabKeys.MembersTabKey && subTabKey == DialogStatTabKeys.MemberProfileTabKey ? ProfileMemberId : null;
            return StatTabUrlState.ToQuery(tab.Key, subTabKey, memberId, Period);
        }
    }

    /// <summary>Null leaves the profile tab on its default, the busiest member.</summary>
    protected string? ProfileMemberId { get; private set; }

    private readonly ReferenceCached<DialogAnalysisResult, MemberProfileLinks> _memberProfileLinks = new();

    protected MemberProfileLinks? MemberProfileLinksFor(DialogAnalysisResult statistics) => statistics.DialogKind == DialogKind.Group
        ? _memberProfileLinks.Get(statistics, group => new MemberProfileLinks(
            DialogId, Period, MemberOptionsOf(group).Select(option => option.Id), OnProfileMemberPicked))
        : null;

    private readonly ReferenceCached<(DialogAnalysisResult Statistics, IReadOnlyList<StatTabDefinition> Tabs, StatTabRow? Row), StatTabLinks> _tabLinks = new();

    /// <summary>In the simple view a link to a tab of the row takes the row's name for it.</summary>
    protected StatTabLinks TabLinksFor(DialogAnalysisResult statistics) => _tabLinks.Get(
        (statistics, VisibleStatTabs, IsSimpleView ? SimpleRow : null),
        sources => new StatTabLinks(DialogId, sources.Tabs, Period, sources.Row));

    private void OnProfileMemberPicked(string memberId)
    {
        ProfileMemberId = memberId;
        SyncUrlState();
    }

    protected void OpenWrapped() =>
        Navigation.NavigateTo(AppRoutes.WithQueryOf(WrappedRouteOf(DialogId, Period), Navigation.Uri));

    public static string WrappedRouteOf(string dialogId, AnalysisPeriod period) => period is YearPeriod { Year: var year }
        ? AppRoutes.DialogWrapped(dialogId, year)
        : AppRoutes.DialogWrapped(dialogId);

    protected DialogListLink ParentList => FullStatistics switch
    {
        { DialogKind: DialogKind.Group } => ConversationLists.Groups,
        { IsBotDialog: true } => ConversationLists.Bots,
        _ => Conversation is { } conversation ? ConversationLists.Of(conversation) : ConversationLists.PrivateChats,
    };

    protected AnalysisPeriod Period { get; private set; } = AnalysisPeriod.AllTime;

    protected DateOnly Today => FullStatistics is { } history ? AppState.StatisticsTodayOf(history) : AppState.StatisticsToday;

    private ShownPeriod? _shownPeriod;

    /// <summary>Rebuilt only on a change, so a re-render does not hand the cascade a new value.</summary>
    protected ShownPeriod ShownPeriod
    {
        get
        {
            var today = Today;
            if (_shownPeriod is null || _shownPeriod.Period != Period || _shownPeriod.Today != today)
                _shownPeriod = new ShownPeriod(Period, today, AppState.HistoryGoesOn);
            return _shownPeriod;
        }
    }

    private readonly PeriodSliceState _periodSlice = new();

    /// <summary>Null while the period's slice is computed, and for a period without messages.</summary>
    protected DialogAnalysisResult? ShownStatistics => FullStatistics is { } history && Period.Bounds(Today) is { } bounds
        ? _periodSlice.Shown(history, bounds)
        : FullStatistics;

    protected bool IsPeriodEmpty =>
        FullStatistics is { } history && Period.Bounds(Today) is { } bounds && _periodSlice.IsEmpty(history, bounds);

    protected string EmptyPeriodText
    {
        get
        {
            DateTime? lastMessageDay = FullStatistics is { } history
                ? history.Configuration.DayBoundary.DayOf(history.WholeDialogStatistics.DateStatistics.LastMessageDate)
                : null;
            return $"No messages in {Period.InSentence}. The last message was on {DateFormat.Day(lastMessageDay)}.";
        }
    }

    protected void OnPeriodChanged(AnalysisPeriod period)
    {
        if (period == Period)
            return;

        Period = period;
        StartSliceIfNeeded();
        SyncUrlState();
    }

    protected void ShowAllTime() => OnPeriodChanged(AnalysisPeriod.AllTime);

    protected bool IsPeriodTimelineCollapsed => AppState.Settings.HasFlag(UserSettings.CollapsePeriodTimeline);

    protected Task OnPeriodTimelineCollapsedChanged(bool isCollapsed) =>
        SavePreferenceAsync(() => ClaimsWriter.SetSettingAsync(UserSettings.CollapsePeriodTimeline, isCollapsed), "the setting");

    private void StartSliceIfNeeded()
    {
        var period = Period;
        var today = Today;
        if (FullStatistics is not { } history || period.Bounds(today) is not { } bounds)
        {
            _periodSlice.Cancel();
            return;
        }

        var settings = AppState.StatisticsSettings;
        var computeSlice = _periodSlice.Request(
            history,
            bounds,
            token => PeriodSliceService.GetSliceAsync(history, period, today, settings, token),
            StateHasChangedSafeAsync);
        if (computeSlice is not null)
            DispatchSubscribedStateChange(computeSlice);
    }

    // The history can be replaced under the page (a reload, changed settings): the slice must follow before re-render.
    protected override void OnSubscribedStateChanged() => DispatchSubscribedStateChange(() =>
    {
        FollowViewMode();
        StartSliceIfNeeded();
        return StateHasChangedSafeAsync();
    });

    // On a page left open into a new day "the last 3 months" end a day later, and any render may be the first to see it.
    protected override void OnAfterRender(bool firstRender)
    {
        base.OnAfterRender(firstRender);
        StartSliceIfNeeded();
    }

    // A highlight, a sub-tab or a profile of the chat Blazor moved the page from must not carry over.
    protected override void OnConversationChanged()
    {
        HighlightedMemberId = null;
        _requestedSubTabKeys.Clear();
        ProfileMemberId = null;
    }

    public override void Dispose()
    {
        _periodSlice.Cancel();
        base.Dispose();
    }
}
