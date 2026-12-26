using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.Application.Pages.Dashboards;

public abstract class ScoutingDashboardComponent : AppStateComponent
{
    private const string UnknownListAge = "unknown";

    [Inject]
    protected IWorkflowOrchestrator Orchestrator { get; set; } = default!;

    /// <summary>The queue is drained up front, so the scout flag, not the queue size, is the real signal.</summary>
    protected virtual bool IsScoutingInProgress
    {
        get
        {
            lock (AppState.Lock)
                return AppState.IsScouting || AppState.DialogScoutingQueue.Count > 0;
        }
    }

    protected bool IsLoadingInProgress => IsScoutingInProgress || AppState.IsRefreshingConversations;

    /// <summary>A refresh replaces the arrays behind every list, so it waits for every scout.</summary>
    protected bool IsRefreshBlocked => _isStartingRefresh || IsLoadingInProgress || AppState.IsAnyScoutingInProgress;

    // Up from the click until the shared refresh has started: the orchestrator's own guard comes only after this list's
    // cache is cleared, so a second click during the clear would start a second refresh once the first has ended.
    private bool _isStartingRefresh;

    /// <summary>Whose cache stores hold the list's counts, photos and cached-message tags.</summary>
    protected abstract ConversationKind Kind { get; }

    protected bool ShowsPhotos => AppState.Services.Has(ProviderCapabilities.Photos);

    protected bool OffersRefresh => AppState.Services.Has(ProviderCapabilities.LiveUpdates);

    // Null until the manifests have been read: the post-auth cache can arrive after this page initializes.
    private IReadOnlySet<string>? _cachedConversationIds;
    private bool _isLoadingCachedConversationIds;

    protected bool HasCachedMessages(string conversationId) =>
        _cachedConversationIds?.Contains(conversationId) == true;

    protected async Task LoadCachedConversationIdsAsync()
    {
        if (_cachedConversationIds is not null || _isLoadingCachedConversationIds)
            return;

        _isLoadingCachedConversationIds = true;
        try
        {
            _cachedConversationIds = await CachedConversations.ReadIdsAsync(AppState, Kind);
        }
        finally
        {
            _isLoadingCachedConversationIds = false;
        }
    }

    protected override void OnSubscribedStateChanged()
    {
        if (_cachedConversationIds is not null)
        {
            base.OnSubscribedStateChanged();
            return;
        }

        DispatchSubscribedStateChange(async () =>
        {
            await LoadCachedConversationIdsAsync();
            StateHasChanged();
        });
    }

    protected void OpenDialog(string dialogId) => Navigation.NavigateTo(AppRoutes.DialogLoading(dialogId));

    /// <summary>A list that cannot change has no age to tell: the header already says where an import's messages end.</summary>
    protected string ListFacts(int total, string noun) => OffersRefresh
        ? $"{NumberFormat.Quantity(total, noun)} · list as of {ListAsOfLabel}"
        : NumberFormat.Quantity(total, noun);

    protected string ListAsOfLabel => AppState.ConversationsFetchedAtUtc is { } fetchedAtUtc
        ? FormatInUserZone(fetchedAtUtc)
        : UnknownListAge;

    /// <summary>In the user's zone, as on the statistics pages, so a late-evening date agrees with theirs.</summary>
    protected string FormatInUserZone(DateTime utc) => DateFormat.DayAndTime(AppState.ToDisplayTime(utc));

    /// <summary>Re-counts every chat here; the other lists re-count only chats whose top message moved.</summary>
    protected async Task RefreshList(bool reloadPhotos)
    {
        if (IsRefreshBlocked || !OffersRefresh)
            return;

        _isStartingRefresh = true;
        try
        {
            // Through the session wrapper, so only this session's values go, not every account's rows.
            if (AppState.Services.CacheService is { } cache)
            {
                await cache.ClearAll(MessageCacheStores.Count(Kind));
                if (reloadPhotos)
                    await cache.ClearAll(MessageCacheStores.Photos(Kind));
            }

            await Orchestrator.RefreshConversationsAsync(AppState);
        }
        finally
        {
            _isStartingRefresh = false;
        }
    }
}
