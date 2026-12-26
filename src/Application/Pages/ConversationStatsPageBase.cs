using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Pages;

/// <summary>A chat's or a channel's statistics: the tab strip kept in the address, and the hop to the loading page while
/// the conversation is not loaded.</summary>
public abstract class ConversationStatsPageBase : AppStateComponent
{
    [CascadingParameter]
    protected HttpContext? HttpContext { get; set; }

    /// <summary>The page's route segment.</summary>
    protected abstract string ConversationId { get; }

    protected abstract DialogId ResidencyKey { get; }

    protected abstract bool HasStatistics { get; }

    protected abstract bool IsEmptyConversation { get; }

    protected abstract string StatisticsRoute { get; }

    protected abstract string LoadingRoute { get; }

    protected abstract IReadOnlyList<StatTabDefinition> VisibleStatTabs { get; }

    protected abstract ConversationHeaderFacts HeaderFacts { get; }

    /// <summary>Each drawn as a tag of its own.</summary>
    protected IReadOnlyList<string> HeaderFactLabels => HeaderFacts.Around(ConversationId);

    // Re-rendering the tab tree cascades to every chart, so background ticks are ignored.
    protected override StateTopic SubscribedTopics => StateTopic.Statistics;

    private string? _requestedTabKey;

    protected StatTabDefinition ActiveTab => StatTabUrlState.ResolveTab(VisibleStatTabs, _requestedTabKey);

    protected string ActiveTabKey => ActiveTab.Key;

    // Skips the page re-render on a tab flip, which would re-run every tab opened so far (+0.35 s on a visited group).
    protected EventCallback<string> TabChanged => new(SilentEventReceiver.Instance, OnTabChanged);

    /// <summary>Cascaded to every tab, which the skipped re-render would otherwise leave unaware of a flip.</summary>
    protected StatTabFlips TabFlips { get; } = new();

    /// <summary>Cascaded to every tab, which a new period or the other view rebuilds; another conversation starts from the
    /// default views.</summary>
    protected CardViews CardViews { get; } = new();

    protected void OnTabChanged(string key)
    {
        if (key == ActiveTabKey)
            return;

        RequestTab(key);
        ShowFlippedTab();
    }

    protected void RequestTab(string key) => _requestedTabKey = key;

    /// <summary>The tabs the one-row strip of the simple view shows.</summary>
    protected abstract IReadOnlyList<StatTabPick> SimpleViewTabs { get; }

    /// <summary>Taken from the settings when the page takes its parameters or a change of state, so a switch of the view
    /// can keep the open tab.</summary>
    private bool? _isSimpleView;

    protected bool IsSimpleView => _isSimpleView ?? AppState.Settings.HasFlag(UserSettings.SimpleView);

    protected void FollowViewMode()
    {
        var isSimpleView = AppState.Settings.HasFlag(UserSettings.SimpleView);
        if (_isSimpleView == isSimpleView)
            return;

        if (_isSimpleView is not null && HasStatistics)
            KeepShownTabAcrossViews();

        _isSimpleView = isSimpleView;
    }

    /// <summary>Runs before the view switches, still in the old one.</summary>
    protected virtual void KeepShownTabAcrossViews()
    {
    }

    /// <summary>For a tree with groups: the row opens a group's sub-tab by asking for both keys.</summary>
    protected virtual void RequestSubTab(string tabKey, string subTabKey)
    {
    }

    private readonly ReferenceCached<IReadOnlyList<StatTabDefinition>, StatTabRow> _simpleRow = new();

    protected StatTabRow SimpleRow => _simpleRow.Get(VisibleStatTabs, tabs => new StatTabRow(tabs, SimpleViewTabs));

    private readonly ReferenceCached<(StatTabRow Row, (string TabKey, string? SubTabKey) Open), IReadOnlyList<StatTabRowItem>> _rowTabs = new();

    /// <summary>The one strip of the simple view; rebuilt only for another open tab, which may be a guest.</summary>
    protected IReadOnlyList<StatTabRowItem> RowTabs =>
        _rowTabs.Get((SimpleRow, ShownTab), sources => sources.Row.Items(sources.Open.TabKey, sources.Open.SubTabKey));

    private readonly ReferenceCached<(IReadOnlyList<StatTabRowItem> Row, IReadOnlyList<PageTabLink> Tree), IReadOnlyList<PageTabLink>> _rowPageTabs = new();

    /// <summary>The tabs the sticky strip lists: the tree, or in the simple view its one row. The same list until the tabs
    /// or their addresses change, as the strip takes it through a cascade that re-renders it for every new list.</summary>
    /// <param name="tree">Every tab with its address, a new list once an address changes.</param>
    /// <param name="urlOf">The address of a tab and a sub-tab, as <paramref name="tree"/> gives them.</param>
    protected IReadOnlyList<PageTabLink> PageTabsOf(IReadOnlyList<PageTabLink> tree, Func<string, string?, string> urlOf) => IsSimpleView
        ? _rowPageTabs.Get((RowTabs, tree), sources => PageTabLink.RowOf(sources.Row, urlOf))
        : tree;

    protected string ActiveRowTabKey => RowTabs.First(item => (item.TabKey, item.SubTabKey) == ShownTab).PaneKey;

    /// <summary>For the strip's key: AntDesign does not open a tab added in the render that asks for it.</summary>
    protected string? GuestPaneKey => IsSimpleView ? RowTabs.FirstOrDefault(item => item.IsGuest)?.PaneKey : null;

    protected EventCallback<string> RowTabChanged => new(SilentEventReceiver.Instance, OnRowTabChanged);

    protected void OnRowTabChanged(string paneKey) =>
        RowTabs.Open(paneKey, () => ShownTab, RequestRowTab, ShowFlippedTab, StateHasChangedSafeAsync);

    private void RequestRowTab(StatTabRowItem picked)
    {
        if (picked.SubTabKey is { } subTabKey)
            RequestSubTab(picked.TabKey, subTabKey);
        RequestTab(picked.TabKey);
    }

    private void ShowFlippedTab()
    {
        TabFlips.Notify();
        SyncUrlState();
    }

    protected virtual string UrlStateQuery => StatTabUrlState.ToQuery(ActiveTabKey, subTabKey: null);

    protected virtual (string TabKey, string? SubTabKey) ShownTab => (ActiveTabKey, null);

    // replace: true — a tab flip is view state, not a history entry; Back should leave the page.
    protected void SyncUrlState() => Navigation.NavigateTo(StatisticsRoute + UrlStateQuery, replace: true);

    protected virtual void ApplyUrlState(StatTabUrlState state) => _requestedTabKey = state.TabKey;

    /// <summary>Blazor reuses the page across a move to another conversation of its kind; the first one comes here too.</summary>
    protected virtual void OnConversationChanged()
    {
    }

    // Re-redirecting a known-empty conversation to the loading page would loop forever.
    private bool NeedsLoading => !HasStatistics && !IsEmptyConversation;

    private string LoadingUrl => AppRoutes.WithQueryOf(LoadingRoute, Navigation.Uri);

    private string? _shownConversationId;

    protected override void OnInitialized()
    {
        base.OnInitialized();

        // The prerender has no OnAfterRender to hop from.
        if (NeedsLoading && HttpContext is { Response.HasStarted: false } prerender)
            prerender.Response.Redirect(LoadingUrl);

        Navigation.LocationChanged += OnLocationChanged;
    }

    // The page's own flips arrive already applied; this catches links between tabs and Back / Forward between them.
    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (!TakeAddress(e.Location))
            return;

        // A same-page navigation keeps the scroll position; a followed link has to start at the top of the tab.
        _scrollToTopAfterRender = e.IsNavigationIntercepted;
        _ = InvokeAsync(StateHasChanged);
    }

    /// <returns>Whether the address of this page changed what it shows, which the page then has to render.</returns>
    protected bool TakeAddress(string location)
    {
        if (new Uri(location).AbsolutePath != StatisticsRoute)
            return false;

        var queryBefore = UrlStateQuery;
        var shownBefore = ShownTab;
        ApplyUrlState(StatTabUrlState.FromUri(location));
        if (UrlStateQuery == queryBefore)
            return false;

        if (ShownTab != shownBefore)
            TabFlips.Notify();
        return true;
    }

    private bool _scrollToTopAfterRender;

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (_shownConversationId != ConversationId)
        {
            _shownConversationId = ConversationId;
            AppState.Residency.KeepOpen(this, ResidencyKey);
            CardViews.Clear();
            OnConversationChanged();
        }

        ApplyUrlState(StatTabUrlState.FromUri(Navigation.Uri));
        FollowViewMode();
    }

    // A switch of the view arrives as a change of state.
    protected override void OnSubscribedStateChanged() => DispatchSubscribedStateChange(() =>
    {
        FollowViewMode();
        return StateHasChangedSafeAsync();
    });

    // After any render, not the first alone: a reused page moves to a conversation that is not loaded, and what the open
    // one shows may be cleared under it. Replace, or Back lands on the page that hops and bounces forward again.
    protected override void OnAfterRender(bool firstRender)
    {
        if (NeedsLoading)
            Navigation.NavigateTo(LoadingUrl, replace: true);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_scrollToTopAfterRender)
        {
            _scrollToTopAfterRender = false;
            await JsInvoker.ScrollToTop();
        }
    }

    public override void Dispose()
    {
        Navigation.LocationChanged -= OnLocationChanged;
        AppState.Residency.ReleaseOpen(this);
        base.Dispose();
    }
}
