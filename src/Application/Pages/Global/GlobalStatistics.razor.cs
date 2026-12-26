using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using static MultiMessengerAnalytics.Application.Navigation.GlobalStatTabKeys;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;

namespace MultiMessengerAnalytics.Application.Pages.Global;

public class GlobalStatisticsComponent : AppStateComponent
{
    [Inject]
    protected IGlobalSummaryStore SummaryStore { get; set; } = default!;

    [Inject]
    protected IWorkflowOrchestrator Orchestrator { get; set; } = default!;

    [Inject]
    protected IGlobalChatSelectionStore SelectionStore { get; set; } = default!;

    [Inject]
    protected DemoMode DemoMode { get; set; } = default!;

    // No run topic: GlobalRunBanner takes the run's ticks and passes on only its start and end.
    protected override StateTopic SubscribedTopics =>
        StateTopic.Settings | StateTopic.DialogsList | StateTopic.Scouting;

    protected DialogKind Scope { get; private set; } = DialogKind.Private;

    protected string ScopeKey
    {
        get => AppRoutes.GlobalScopeKeyOf(Scope);
        set => Scope = AppRoutes.GlobalScopeOfKey(value) ?? DialogKind.Private;
    }

    protected string ActiveTabKey { get; set; } = DefaultTabKey;

    private const string DefaultTabKey = OverviewTabKey;

    /// <summary><see langword="null"/> is the active scope's default set.</summary>
    private IReadOnlyList<string>? _chatColumnKeys;

    /// <summary><see langword="null"/> is the default pair, which follows the highlighted chat.</summary>
    private IReadOnlyList<string>? _comparedChatKeys;

    private readonly Dictionary<string, string> _requestedSubTabKeys = [];

    private StatTabDefinition ActiveTab => TabDefinitions.First(tab => tab.Key == ActiveTabKey);

    protected string? ActiveSubTabKey(StatTabDefinition tab) =>
        StatTabUrlState.ResolveSubTabKey(tab, _requestedSubTabKeys.GetValueOrDefault(tab.Key));

    private void ApplyQueryState() => Apply(GlobalStatisticsUrlState.Parse(Navigation.Uri, TabDefinitions));

    private void Apply(GlobalStatisticsUrlState state)
    {
        // Chat keys are kind-qualified, so a highlight does not carry over to the other scope.
        if (state.Scope != Scope)
            HighlightedChatId = null;

        Scope = state.Scope;
        ActiveTabKey = state.TabKey ?? DefaultTabKey;
        if (state.SubTabKey is { } subTabKey)
            _requestedSubTabKeys[ActiveTabKey] = subTabKey;
        _chatColumnKeys = state.ColumnKeys;
        _comparedChatKeys = state.CompareKeys;
    }

    private string ShownUrl => UrlOf(ActiveTabKey, ActiveSubTabKey(ActiveTab));

    // replace: true — scope/tab flips are view state, not history entries; Back should leave the page.
    private void SyncUrlState() => Navigation.NavigateTo(ShownUrl, replace: true);

    private void OnChatColumnsChanged(IReadOnlyList<string>? columnKeys)
    {
        _chatColumnKeys = columnKeys;
        SyncUrlState();
    }

    private void OnComparedChatsChanged(IReadOnlyList<string> chatKeys)
    {
        _comparedChatKeys = chatKeys;
        SyncUrlState();
    }

    // Silent: a tab flip changes nothing the page renders itself, and a re-render would redraw the header and banners.
    protected EventCallback<string> TabChanged => new(SilentEventReceiver.Instance, OnTabChanged);

    protected EventCallback<string> SubTabChanged(StatTabDefinition parent) =>
        new(SilentEventReceiver.Instance, (Action<string>)(key => OnSubTabChanged(parent, key)));

    protected void OnTabChanged(string key)
    {
        // The strip reports a tab the address opened too. After two quick clicks the browser still returns the first one's
        // address: answered with a navigation of its own, the two would chase each other for good.
        if (key == ActiveTabKey)
            return;

        ActiveTabKey = key;
        SyncUrlState();
    }

    protected void OnSubTabChanged(StatTabDefinition parent, string key)
    {
        if (key == ActiveSubTabKey(parent))
            return;

        _requestedSubTabKeys[parent.Key] = key;
        if (parent.Key == ActiveTabKey)
            SyncUrlState();
    }

    private (string TabKey, string? SubTabKey) ShownTab => (ActiveTabKey, ActiveSubTabKey(ActiveTab));

    protected bool IsSimpleView => AppState.Settings.HasFlag(UserSettings.SimpleView);

    // A group gives the row no tab but its first, so it opens the same sub-tab in both views and a switch keeps the shown one.
    private StatTabRow? _simpleRow;

    private StatTabRow SimpleRow => _simpleRow ??= new StatTabRow(TabDefinitions, SimpleViewTabs, TitleOf, namesEveryGuestsGroup: true);

    private (DialogKind Scope, (string TabKey, string? SubTabKey) Open, IReadOnlyList<StatTabRowItem> Items)? _rowTabs;

    /// <summary>The one strip of the simple view; rebuilt only for another open tab or scope, which names a tab anew.</summary>
    protected IReadOnlyList<StatTabRowItem> RowTabs
    {
        get
        {
            var open = ShownTab;
            if (_rowTabs is not { } built || built.Scope != Scope || built.Open != open)
                _rowTabs = built = (Scope, open, SimpleRow.Items(open.TabKey, open.SubTabKey));

            return built.Items;
        }
    }

    protected string ActiveRowTabKey => RowTabs.First(item => (item.TabKey, item.SubTabKey) == ShownTab).PaneKey;

    /// <summary>AntDesign measures a strip's overflow only when the strip first renders, and does not open a tab added in
    /// the render that asks for it.</summary>
    protected (bool IsSimpleView, string? GuestKey) TabsKey =>
        (IsSimpleView, IsSimpleView ? RowTabs.FirstOrDefault(item => item.IsGuest)?.PaneKey : null);

    protected EventCallback<string> RowTabChanged => new(SilentEventReceiver.Instance, OnRowTabChanged);

    protected IDictionary<string, object> RowTabParametersOf(StatTabRowItem item) => TabParametersFor(item.SubTabKey ?? item.TabKey);

    protected void OnRowTabChanged(string paneKey) =>
        RowTabs.Open(paneKey, () => ShownTab, RequestRowTab, SyncUrlState, StateHasChangedSafeAsync);

    private void RequestRowTab(StatTabRowItem picked)
    {
        if (picked.SubTabKey is { } subTabKey)
            _requestedSubTabKeys[picked.TabKey] = subTabKey;
        ActiveTabKey = picked.TabKey;
    }

    /// <summary>The tabs with addresses, as the sticky strip lists them — the tree, or in the simple view its one row: an
    /// address keeps the scope and the chat table's state.</summary>
    protected IReadOnlyList<PageTabLink> PageTabs => IsSimpleView
        ? PageTabLink.RowOf(RowTabs, UrlOf)
        : PageTabLink.TreeOf(TabDefinitions, TitleOf, UrlOf);

    private string UrlOf(string tabKey, string? subTabKey) =>
        new GlobalStatisticsUrlState(Scope, tabKey, subTabKey, _chatColumnKeys, _comparedChatKeys).ToUrl();

    // The page's own flips arrive already applied; this catches links to the page and Back / Forward within it.
    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (!TakeAddress(e.Location))
            return;

        // A same-page navigation keeps the scroll position; a followed link has to start at the top of the tab.
        _scrollToTopAfterRender = e.IsNavigationIntercepted;
        DispatchSubscribedStateChange(ShowAddressAsync);
    }

    /// <returns>Whether the address of this page changed what it shows, which the page then has to render.</returns>
    protected bool TakeAddress(string location)
    {
        var address = new Uri(location);
        var shownBefore = ShownUrl;
        if (address.AbsolutePath != AppRoutes.GlobalStatistics || address.PathAndQuery == shownBefore)
            return false;

        Apply(GlobalStatisticsUrlState.Parse(location, TabDefinitions));
        return ShownUrl != shownBefore;
    }

    private async Task ShowAddressAsync()
    {
        var read = ScopeCache.EnsureLoadedAsync(Scope);
        // A scope not read yet shows its skeleton meanwhile.
        if (!read.IsCompleted)
            await StateHasChangedSafeAsync();

        await read;
        await StateHasChangedSafeAsync();
    }

    private bool _scrollToTopAfterRender;

    protected override void OnInitialized()
    {
        base.OnInitialized();

        // Before the first await: a change of state may draw the page while it still initializes.
        ApplyQueryState();
        Navigation.LocationChanged += OnLocationChanged;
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
        base.Dispose();
    }

    /// <summary>A kind-qualified <see cref="GlobalPresentationContext.ChatKey(ChatSummary)"/>.</summary>
    protected string? HighlightedChatId { get; set; }

    // AntDesign keeps text typed while the list is closed, even over the placeholder after a clear, so a clear
    // re-creates the picker.
    protected int ChatSearchKey { get; private set; }

    protected void ResetChatSearch() => ChatSearchKey++;

    protected sealed record ChatPickerOption(string Key, string Name);

    protected IReadOnlyList<ChatPickerOption> ChatPickerOptions => CurrentResult is null
        ? []
        : BuildChatPickerOptions(CurrentResult);

    private static IReadOnlyList<ChatPickerOption> BuildChatPickerOptions(GlobalAnalysisResult result)
    {
        var chatNames = new GlobalChatNames(result);
        return [.. result.ChatRows
            .OrderByDescending(row => row.Summary.All.MessagesCount)
            .Select(row => new ChatPickerOption(GlobalPresentationContext.ChatKey(row), chatNames.Of(row)))];
    }

    private GlobalScopeCache? _scopeCache;

    private GlobalScopeCache ScopeCache => _scopeCache ??= new GlobalScopeCache(SummaryStore, SelectionStore, AppState);

    /// <summary>Keys and order are part of the page's URL state.</summary>
    protected static readonly IReadOnlyList<StatTabDefinition> TabDefinitions =
    [
        new(OverviewTabKey, "Overview", Fas.Calculator, typeof(Tabs.GlobalOverviewTab), []),
        new(SignalsTabKey, "Signals & changes", Fas.Bell, typeof(Tabs.GlobalSignalsTab), []),
        new(ChatsTabKey, "Chats", Fas.Comments, null,
        [
            new(ChatsComparisonTabKey, "Comparison", Fas.PeopleArrows, typeof(Tabs.GlobalChatsComparisonTab), []),
            new(ChatsBreakdownTabKey, "Breakdown", Fas.ChartColumn, typeof(Tabs.GlobalChatsBreakdownTab), []),
        ]),
        new(AggregatesTabKey, "Aggregates", Fas.BalanceScale, null,
        [
            new(AggregatesCountsTabKey, "Counts", Fas.Hashtag, typeof(Tabs.GlobalAggregatesCountsTab), []),
            new(AggregatesTextTabKey, "Text", Fas.FileWord, typeof(Tabs.GlobalAggregatesTextTab), []),
            new(AggregatesMediaTabKey, "Media", Fas.PhotoVideo, typeof(Tabs.GlobalAggregatesMediaTab), []),
            new(AggregatesTimeTabKey, "Time", Fas.Clock, typeof(Tabs.GlobalAggregatesTimeTab), []),
        ]),
        new(OverTimeTabKey, "Over time", Fas.ArrowTrendUp, typeof(Tabs.GlobalOverTimeTab), []),
        new(RelationshipsTabKey, "Relationships", Fas.HeartPulse, null,
        [
            new(LifecycleTabKey, "Lifecycle", Fas.Seedling, typeof(Tabs.GlobalRelationshipsLifecycleTab), []),
            new(LeaguesTabKey, "Leagues", Fas.RankingStar, typeof(Tabs.GlobalRelationshipsLeaguesTab), []),
            new(StyleLanguageTabKey, "Style & language", Fas.Language, typeof(Tabs.GlobalRelationshipsStyleLanguageTab), []),
        ]),
        new(RecordsTabKey, "Records", Fas.Trophy, typeof(Tabs.GlobalRecordsTab), []),
    ];

    /// <summary>The tabs the one-row strip of the simple view shows.</summary>
    protected static readonly IReadOnlyList<StatTabPick> SimpleViewTabs =
    [
        new(OverviewTabKey),
        new(SignalsTabKey),
        new(ChatsTabKey, ChatsComparisonTabKey, "Chats"),
        new(OverTimeTabKey),
        new(RecordsTabKey),
    ];

    /// <summary>Groups have no style mirroring, so the tab holds only languages; the key stays the same.</summary>
    protected string TitleOf(StatTabDefinition tab) =>
        tab.Key == StyleLanguageTabKey && Scope == DialogKind.Group ? "Languages" : tab.Title;

    protected bool IsLoaded => ScopeCache.IsLoaded(Scope);

    protected bool HasReadFailed => ScopeCache.HasFailed(Scope);

    protected const string ReadFailureHeading = "Global statistics could not be read";

    protected const string ReadFailureReason = "The summaries saved on this computer did not open.";

    protected Task ReadAgainAsync() => ScopeCache.EnsureLoadedAsync(Scope);

    // Before sign-in completes the user is not known yet, and the page waits as for any scope.
    protected bool CountsNoOneAsOwner => AppState.User is not null && AppState.OwnerUserId is null;
    protected GlobalAnalysisResult? CurrentResult => ScopeCache.ResultOf(Scope);
    protected GlobalFreshness CurrentFreshness => ScopeCache.FreshnessOf(Scope);
    protected IReadOnlyDictionary<string, string> CurrentChatNames => ScopeCache.ChatNamesOf(Scope);
    private DateTime? CurrentCoverageAsOfUtc => ScopeCache.CoverageAsOfUtcOf(Scope);

    protected int CoverageChats => CurrentResult?.ChatRows.Count ?? 0;

    protected string CoverageLabel =>
        $"{NumberFormat.Quantity(CoverageChats, "chat")} · {NumberFormat.Quantity(CoverageMessages, "message")}";
    protected long CoverageMessages => CurrentResult?.All.MessagesCount ?? 0;

    protected string CoverageAsOfLabel => DateFormat.DayAndTime(AppState.ToDisplayTime(CurrentCoverageAsOfUtc)) ?? Placeholder.Missing;

    protected bool OffersGroups => AppState.Services.Offers(ConversationKinds.Groups);

    protected IReadOnlyList<GlobalStartFact> FirstRunFacts => GlobalStartCard.FirstRunFacts(
        GlobalRunWording.Of(AppState.Services),
        AppState.Caches(UserSettings.CacheMessages),
        GlobalStartCard.FirstRunEstimate(ScopeCache.PickerInputs, AppState, ScopeCache.FirstRunScopes(Scope)),
        AppState.Services.MessengerName);

    protected GlobalLoadingProgress? ActiveRun => AppState.GlobalLoading is { IsRunning: true } run ? run : null;

    /// <summary>Hidden mid-run and until its summaries are read: no Refresh or Recompute can start, and the run may refresh
    /// these chats. In a demo they never can.</summary>
    protected bool ShowsFreshnessBanner => ActiveRun is null && ScopeCache.IsCurrent(Scope) && !DemoMode.IsOn && CurrentFreshness.HasStale;

    // Read only by the tab strip, which renders behind the IsLoaded gate, so the scope's result is present.
    /// <param name="tabKey">The key of the tab that shows a view: a tab without sub-tabs, or a sub-tab.</param>
    protected IDictionary<string, object> TabParametersFor(string tabKey)
    {
        var parameters = new Dictionary<string, object> { ["Result"] = CurrentResult!, ["Scope"] = Scope };
        if (tabKey == SignalsTabKey)
        {
            parameters[nameof(Tabs.GlobalSignalsTabComponent.NewMessagesChatKeys)] = NewMessagesChatKeys;
            // DynamicComponent types its values non-null, yet a null value does set the parameter to null.
            parameters[nameof(Tabs.GlobalSignalsTabComponent.ChatListDay)] = ChatListDay!;
            parameters[nameof(Tabs.GlobalSignalsTabComponent.RefreshChatList)] = EventCallback.Factory.Create(this, RefreshChatListAsync);
            return parameters;
        }
        if (tabKey != ChatsComparisonTabKey)
            return parameters;

        // Always supplied, even for the default set: a parameter the parent stops passing keeps its last value.
        parameters[nameof(Tabs.GlobalChatsComparisonTabComponent.ColumnKeys)] =
            _chatColumnKeys ?? ChatTableColumns.DefaultKeys(Scope == DialogKind.Group);
        parameters[nameof(Tabs.GlobalChatsComparisonTabComponent.ColumnKeysChanged)] =
            EventCallback.Factory.Create<IReadOnlyList<string>?>(this, OnChatColumnsChanged);
        parameters[nameof(Tabs.GlobalChatsComparisonTabComponent.CompareKeys)] = _comparedChatKeys ?? Array.Empty<string>();
        parameters[nameof(Tabs.GlobalChatsComparisonTabComponent.CompareKeysChanged)] =
            EventCallback.Factory.Create<IReadOnlyList<string>>(this, OnComparedChatsChanged);
        return parameters;
    }

    /// <summary>A new set on every read, so a tab compares contents, never references.</summary>
    private IReadOnlySet<string> NewMessagesChatKeys => CurrentFreshness.NeedsDownload
        .Select(selection => selection.Id?.Id)
        .OfType<string>()
        .Select(dialogId => GlobalPresentationContext.ChatKey(Scope, dialogId))
        .ToHashSet(StringComparer.Ordinal);

    protected override async Task OnInitializedAsync()
    {
        // The store rides the post-auth circuit, not the prerender pass.
        if (IsPrerendering)
            return;

        // A circuit landing here first still needs scouting for an honest stale count; both calls are idempotent.
        await Orchestrator.StartDialogScoutingAsync(AppState);
        await Orchestrator.StartGroupScoutingAsync(AppState);

        await ScopeCache.EnsureLoadedAsync(Scope);
    }

    // Marshaled onto the circuit dispatcher: the handler mutates the page's scope caches, which renders read.
    protected override void OnSubscribedStateChanged() => DispatchSubscribedStateChange(OnSubscribedStateChangedAsync);

    private async Task OnSubscribedStateChangedAsync()
    {
        await ScopeCache.EnsureLoadedAsync(Scope);
        await StateHasChangedSafeAsync();
    }

    // The callback re-renders the page once the read is done.
    protected Task OnRunStateChangedAsync() => ScopeCache.EnsureLoadedAsync(Scope);

    protected async Task OnScopeChangedAsync()
    {
        // Chat keys are kind-qualified and the scopes offer different columns, so nothing carries over.
        HighlightedChatId = null;
        _chatColumnKeys = null;
        _comparedChatKeys = null;
        SyncUrlState();
        await ScopeCache.EnsureLoadedAsync(Scope);
        await StateHasChangedSafeAsync();
    }

    protected async Task RefreshChatListAsync() => await Orchestrator.RefreshConversationsAsync(AppState);

    private DateTime? ChatListDay => AppState.ToDisplayTime(AppState.ConversationsFetchedAtUtc) is { } fetchedAt
        ? AppState.StatisticsSettings.DayBoundary.DayOf(fetchedAt)
        : null;

    protected void GoToGlobalLoading() => Navigation.NavigateTo(AppRoutes.GlobalLoadingFor(Scope));
}
