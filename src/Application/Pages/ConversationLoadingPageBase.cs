using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Components.Layout;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Pages;

public abstract class ConversationLoadingPageBase : AppStateComponent
{
    [Inject]
    protected IWorkflowOrchestrator Orchestrator { get; set; } = default!;

    [Inject]
    protected TimeProvider Clock { get; set; } = default!;

    // DialogsList: a cold start (a reload redirected from statistics) lands here before the conversation lists fill.
    protected override StateTopic SubscribedTopics => StateTopic.DialogLoading | StateTopic.DialogsList;

    /// <summary>The page's route segment.</summary>
    protected abstract string ConversationId { get; }

    /// <summary>Null until the conversation lists hold it.</summary>
    protected ConversationDescriptor? Conversation => _visit.Conversation ??= FindConversation();

    protected abstract ConversationDescriptor? FindConversation();

    protected abstract DialogId? ResidencyKey { get; }

    protected abstract string ItemsNoun { get; }

    protected abstract string LoadingNoun { get; }

    protected abstract bool HasStatistics(DialogId residencyKey);

    protected abstract Task StartLoadingAsync();

    protected abstract string StatisticsUrl { get; }

    protected abstract IReadOnlyList<DialogListLink> ListsToLookIn { get; }

    // Before the lists load, a missing conversation is only a slow first list request.
    protected string? NotInListHeading => AppState.IsConversationListLoaded && Conversation is null
        ? $"This {LoadingNoun} is not in your chat list"
        : null;

    // The chat list first: without it the conversation's own load only waits.
    protected string? FailureReason => AppState.DashboardFailure
        ?? (ResidencyKey is { } key ? AppState.Residency.GetLoadFailure(key) : null);

    protected string FailureHeading => AppState.IsConversationListLoaded
        ? $"This {LoadingNoun} could not be loaded"
        : ConversationListLoadingComponent.FailureHeading;

    private bool DownloadComplete => ResidencyKey is { } key && AppState.Residency.HasAssembledMessages(key);

    /// <summary>What the page keeps of the conversation it shows. Blazor reuses the page across a move to another one, which
    /// begins a new visit: a start of the one before that ends later settles only its own.</summary>
    private sealed class Visit
    {
        public ConversationDescriptor? Conversation { get; set; }

        public bool IsStarted { get; set; }

        // Forwarding before the re-open's freshness check settles would show the snapshot the start is about to drop.
        public bool IsStartSettled { get; set; }

        public ChunkLoadEta? DownloadEta { get; set; }
    }

    private Visit _visit = new();

    private string? _visitedId;

    protected bool IsCheckingForNewMessages => !_visit.IsStartSettled && Conversation is not null;

    // An empty conversation has no statistics but is ready: its statistics page shows an empty state.
    protected bool ReadyForStatistics => ResidencyKey is { } key && !IsCheckingForNewMessages
        && (HasStatistics(key) || AppState.Residency.IsEmptyConversation(key));

    protected bool IsRedirecting => DownloadComplete && ReadyForStatistics;

    protected bool IsCalculatingStatistics => DownloadComplete && !IsCheckingForNewMessages;

    /// <summary>Called from the markup, so the hop happens in the render that finds the statistics ready.</summary>
    protected void ForwardToStatistics() =>
        // replace: the loading hop must not stay in history, or Back from statistics bounces forward again.
        Navigation.NavigateTo(StatisticsUrl, forceLoad: false, replace: true);

    private ProviderWait? MessengerWait => ResidencyKey is { } key ? AppState.Residency.GetProviderWait(key) : null;

    private CountdownTicker? _waitCountdown;

    // Only while the messenger's pause lasts: no other stage changes by itself.
    private void KeepWaitCountdown()
    {
        if (IsPrerendering)
            return;

        var wait = MessengerWait;
        if (wait is not null)
        {
            _waitCountdown ??= new CountdownTicker(Clock, StateHasChangedSafeAsync);
            DownloadEta.PauseUntil(wait.Until, DownloadedChunksCount);
        }

        _waitCountdown?.Keep(wait is not null);
    }

    protected string Stage
    {
        get
        {
            if (MessengerWait is { } wait)
                return wait.Sentence(Clock.GetUtcNow()) + TimeLeftSuffix;
            if (!DownloadComplete)
                return $"Loading {LoadingNoun}…{TimeLeftSuffix}";
            if (ReadyForStatistics)
                return "Redirecting…";
            if (IsCheckingForNewMessages)
                return $"Checking for new {ItemsNoun}…";

            return "Calculating statistics…";
        }
    }

    // The pause alone would read as all there is to wait for.
    private string TimeLeftSuffix =>
        !DownloadComplete && DownloadTimeLeft is { } timeLeft ? $" · {timeLeft.FormatEstimate()} left" : string.Empty;

    private bool IsInDeterminateMode =>
        Conversation?.MessagesCount is not null && ResidencyKey is { } key && AppState.Residency.HasMessageChunks(key);

    private int DownloadedChunksCount => ResidencyKey is { } key ? AppState.Residency.GetLoadedChunkCount(key) : 0;
    private int TotalChunksCount => DialogLoadingWorkflow.ChunksOf(Conversation?.MessagesCount ?? 0);
    private int LoadedChunksForDisplay => Math.Min(DownloadedChunksCount, TotalChunksCount);

    // Messages already on this computer are read without a pause.
    private ChunkLoadEta DownloadEta =>
        _visit.DownloadEta ??= new ChunkLoadEta(isRationed: AppState.Services.Has(ProviderCapabilities.RemoteHistory), Clock);

    // Only a load that fetches every chunk is timed: a cached base re-reads the cache almost at once.
    private TimeSpan? DownloadTimeLeft =>
        ResidencyKey is { } key && AppState.Residency.GetExpectedNetworkChunkCount(key) == TotalChunksCount
            ? DownloadEta.TimeLeft(DownloadedChunksCount, AppState.Residency.GetExpectedChunkCount(key))
            : null;

    private int TotalMessagesCount => Conversation?.MessagesCount ?? 0;
    private int LoadedMessagesForDisplay => DownloadComplete
        ? TotalMessagesCount
        : Math.Min(DownloadedChunksCount * DialogLoadingWorkflow.MessageChunkSize, TotalMessagesCount);

    protected string? MessagesLoadingStatus => IsInDeterminateMode || (DownloadComplete && Conversation?.MessagesCount is not null)
        ? $"{NumberFormat.Integer(LoadedMessagesForDisplay)} / {NumberFormat.Integer(TotalMessagesCount)} {ItemsNoun}"
        : null;

    protected override async Task OnParametersSetAsync()
    {
        if (_visitedId == ConversationId)
            return;

        _visitedId = ConversationId;
        _visit = new Visit();
        await TryStartLoadingAsync();
        KeepWaitCountdown();
    }

    protected override void OnSubscribedStateChanged() => DispatchSubscribedStateChange(OnSubscribedStateChangedAsync);

    protected async Task OnSubscribedStateChangedAsync()
    {
        await TryStartLoadingAsync();
        KeepWaitCountdown();
        await StateHasChangedSafeAsync();
    }

    public override void Dispose()
    {
        _waitCountdown?.Dispose();
        base.Dispose();
    }

    // A time zone saved while the chat was being analyzed ends its load without a result: nothing is on its way any more.
    private bool IsLoadGone => _visit.IsStartSettled && ResidencyKey is { } key && !AppState.Residency.IsLoadStarted(key)
        && !ReadyForStatistics && FailureReason is null;

    private async Task TryStartLoadingAsync()
    {
        if (IsPrerendering || Conversation is null)
            return;

        var visit = _visit;
        if (visit.IsStarted && !IsLoadGone)
            return;

        visit.IsStarted = true;
        visit.DownloadEta = null;
        await StartLoadingAsync();
        visit.IsStartSettled = true;
    }

    protected async Task RetryAsync()
    {
        // A load already started waits for the chat list by itself; one not started yet starts when the list lands.
        if (AppState.DashboardFailure is not null)
        {
            await Orchestrator.StartDashboardAsync(AppState);
            return;
        }

        _visit.DownloadEta = null;
        await StartLoadingAsync();
    }

    protected double GetProgressValue()
    {
        // Not the chunk counters: they are freed once the corpus is assembled and would snap the bar back to 0.
        if (DownloadComplete)
            return 100;

        if (!IsInDeterminateMode || TotalChunksCount == 0)
            return 0;

        return Math.Floor(100 * (double)LoadedChunksForDisplay / TotalChunksCount);
    }
}
