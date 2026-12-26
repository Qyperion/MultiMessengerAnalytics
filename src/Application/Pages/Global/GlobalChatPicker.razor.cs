using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.Global;

/// <summary>Rereads the persisted state on each show, so after a run the state column reflects what it wrote.</summary>
public class GlobalChatPickerComponent : AppStateComponent
{
    [Inject]
    protected IGlobalSummaryStore SummaryStore { get; set; } = default!;

    [Inject]
    protected IGlobalChatSelectionStore SelectionStore { get; set; } = default!;

    [Inject]
    protected IWorkflowOrchestrator Orchestrator { get; set; } = default!;

    /// <summary>Kept by the page, like <see cref="GroupFilter"/>, so the text survives the run view.</summary>
    [Parameter]
    public string? PrivateFilter { get; set; }

    [Parameter]
    public EventCallback<string?> PrivateFilterChanged { get; set; }

    [Parameter]
    public string? GroupFilter { get; set; }

    [Parameter]
    public EventCallback<string?> GroupFilterChanged { get; set; }

    [Parameter]
    public EventCallback<IReadOnlyList<GlobalChatSelection>> OnStart { get; set; }

    [Parameter]
    public string StatisticsRoute { get; set; } = AppRoutes.GlobalStatistics;

    /// <summary>On the first run there are no statistics to go back to.</summary>
    protected bool HasStatistics => _storedSummaries.Count > 0;

    protected void BackToStatistics() => Navigation.NavigateTo(StatisticsRoute);

    protected override StateTopic SubscribedTopics => StateTopic.DialogsList | StateTopic.Scouting;

    private GlobalPickerInputs _inputs = GlobalPickerInputs.Defaults;
    private readonly Dictionary<(ConversationKind Kind, string Id), ChatSummary> _storedSummaries = [];
    private readonly Dictionary<(ConversationKind Kind, string Id), EmptyChatMark> _emptyChats = [];
    private bool _persistedLoaded;
    private bool _persistedReadFailed;
    private Task? _persistedRead;

    protected IReadOnlyList<GlobalChatPickerRow> PrivateRows { get; private set; } = [];
    protected IReadOnlyList<GlobalChatPickerRow> GroupRows { get; private set; } = [];

    protected bool OffersBots => AppState.Services.Offers(ConversationKinds.Bots);

    // Without a member list the provider's count is not a roster's, so the Groups list leaves it out as well.
    protected bool ShowsMembers => AppState.Services.Tells(ProviderData.Roster);

    protected string OffByDefaultText => GlobalPickerGuide.OffByDefault(
        OffersBots && AppState.StatisticsSettings.GlobalExcludeBots,
        AppState.Services.ServiceAccountIds.Count > 0 ? AppState.Services.MessengerName : null,
        AppState.Services.OwnChatName);

    protected bool ListsLoaded => AppState.IsConversationListLoaded;

    protected override async Task OnInitializedAsync()
    {
        if (IsPrerendering)
            return;

        await LoadPersistedAsync();
        RebuildRows();
    }

    // On the circuit dispatcher: the handler mutates the row/summary caches that renders read.
    protected override void OnSubscribedStateChanged() => DispatchSubscribedStateChange(OnSubscribedStateChangedAsync);

    private async Task OnSubscribedStateChangedAsync()
    {
        if (!_persistedLoaded)
            await LoadPersistedAsync();
        ApplyChatList();

        await StateHasChangedSafeAsync();
    }

    /// <summary>A refresh replaces the conversation arrays, so the rows are rebuilt from them before the check reads
    /// its verdict off the plan.</summary>
    protected void ApplyChatList()
    {
        RebuildRows();

        if (_newMessagesCheck.IsChecking && !AppState.IsRefreshingConversations && !AppState.IsAnyScoutingInProgress)
            _newMessagesCheck.Complete(AppState.ConversationsFetchedAtUtc, RunPlan);
    }

    protected bool IsReadingPersisted => _persistedRead is { IsCompleted: false };

    /// <summary>Without its summaries the picker takes every chat for one never summarized.</summary>
    protected bool HasPersistedReadFailed => _persistedReadFailed && !_persistedLoaded;

    protected const string PersistedReadFailureHeading = "Your Global summaries could not be read";

    protected const string PersistedReadFailureReason =
        "Until they are, every chat shows as not summarized and the estimate counts it in full.";

    protected async Task ReadPersistedAgainAsync()
    {
        await LoadPersistedAsync();
        RebuildRows();
    }

    private Task LoadPersistedAsync() =>
        _persistedRead is { IsCompleted: false } inFlight ? inFlight : _persistedRead = ReadPersistedAsync();

    private async Task ReadPersistedAsync()
    {
        // The stores ride the post-auth circuit cache; before MainLayout assigns it every call throws.
        if (AppState.Services.CacheService is not { } cache)
            return;

        try
        {
            // The cache reads synchronously and decrypts every summary: seconds of frozen circuit for a hundred chats.
            var persisted = await Task.Run(() => ReadPersistedOffCircuitAsync(cache));

            _inputs = persisted.Inputs;

            _storedSummaries.Clear();
            foreach (var (kind, summary) in persisted.Summaries)
                _storedSummaries[(kind, summary.DialogId)] = summary;

            _emptyChats.Clear();
            foreach (var (kind, mark) in persisted.EmptyChats)
                _emptyChats[(kind, mark.DialogId)] = mark;

            _persistedLoaded = true;
            _persistedReadFailed = false;
        }
        catch (Exception ex)
        {
            // The picker still works on its defaults, and says so.
            Log.Warning(ex, "Failed to load persisted global-picker state");
            _persistedReadFailed = true;
        }
    }

    private sealed record PersistedPickerState(
        GlobalPickerInputs Inputs,
        IReadOnlyList<(ConversationKind Kind, ChatSummary Summary)> Summaries,
        IReadOnlyList<(ConversationKind Kind, EmptyChatMark Mark)> EmptyChats);

    private async Task<PersistedPickerState> ReadPersistedOffCircuitAsync(ICacheService cache)
    {
        var inputs = await GlobalPickerInputs.ReadAsync(SelectionStore, cache, AppState.Caches(UserSettings.CacheMessages));

        var summaries = new List<(ConversationKind Kind, ChatSummary Summary)>();
        foreach (var stored in await SummaryStore.GetAll(DialogKind.Private))
            summaries.Add((ConversationKind.Private, stored.Summary));
        foreach (var stored in await SummaryStore.GetAll(DialogKind.Group))
            summaries.Add((ConversationKind.Group, stored.Summary));

        var emptyChats = new List<(ConversationKind Kind, EmptyChatMark Mark)>();
        foreach (var mark in await SummaryStore.GetEmptyMarks(DialogKind.Private))
            emptyChats.Add((ConversationKind.Private, mark));
        foreach (var mark in await SummaryStore.GetEmptyMarks(DialogKind.Group))
            emptyChats.Add((ConversationKind.Group, mark));

        return new PersistedPickerState(inputs, summaries, emptyChats);
    }

    private void RebuildRows()
    {
        var basis = SummaryBasis.Of(AppState.StatisticsSettings.ToConfiguration(), AppState.ZoneTimeline.Key);

        PrivateRows = _inputs.RowsFor(AppState, ConversationKind.Private, (id, scouted) => StateOf(ConversationKind.Private, id, scouted, basis));
        GroupRows = _inputs.RowsFor(AppState, ConversationKind.Group, (id, scouted) => StateOf(ConversationKind.Group, id, scouted, basis));
    }

    private GlobalSummaryState StateOf(ConversationKind kind, string? id, ScoutedSignal scouted, SummaryBasis basis)
    {
        if (id is null)
            return GlobalSummaryState.None;

        if (!_storedSummaries.TryGetValue((kind, id), out var summary))
            return _emptyChats.TryGetValue((kind, id), out var empty)
                   && empty.HoldsFor(basis.ZonesKey, scouted.LastMessageId, scouted.LastMessageDate, scouted.ContentStamp)
                ? GlobalSummaryState.Empty
                : GlobalSummaryState.None;

        var staleness = ChatSummaryStaleness.Classify(summary, basis, scouted.LastMessageId, scouted.LastMessageDate, scouted.ContentStamp);
        return staleness == SummaryStaleness.Fresh ? GlobalSummaryState.Fresh : GlobalSummaryState.Stale;
    }

    protected GlobalChatSelectionState Selection => _inputs.Selection;

    private bool IsSelected(GlobalChatPickerRow row) => Selection.IsSelected(row);

    protected async Task ToggleAsync((IReadOnlyList<GlobalChatPickerRow> Rows, bool Included) toggle)
    {
        if (IsCheckingForNewMessages)
            return;

        Selection.SetMany(toggle.Rows, toggle.Included);
        _newMessagesCheck.Reset();
        await PersistSelectionAsync();
    }

    private async Task PersistSelectionAsync()
    {
        try
        {
            await SelectionStore.Save(Selection.ToOverrides());
        }
        catch (Exception ex)
        {
            // Persistence is best-effort: a failed save must not block picking or starting a run.
            Log.Warning(ex, "Failed to persist global-picker selection");
        }
    }

    /// <summary>Derived from the selection, not the last click.</summary>
    protected string? PrivateSelectionPreset => GlobalPrivatePresets.Of(Selection, PrivateRows);

    protected async Task ApplyPrivatePresetAsync(string preset)
    {
        if (IsCheckingForNewMessages)
            return;

        _newMessagesCheck.Reset();
        GlobalPrivatePresets.Apply(Selection, PrivateRows, preset);
        await PersistSelectionAsync();
    }

    private IReadOnlyList<GlobalChatPickerRow> AllSelectedRows =>
        [.. PrivateRows.Concat(GroupRows).Where(IsSelected)];

    protected int TotalSelectedCount => AllSelectedRows.Count;
    /// <summary>Null while scouting still counts a selected chat.</summary>
    protected GlobalDownloadEstimate? Estimate =>
        GlobalPickerInputs.EstimateOnceCounted(AllSelectedRows, Wording, AppState.IsCountingMessages);
    protected bool CanStart => TotalSelectedCount > 0 && (ListCanChange || RunPlan.HasWork);

    protected GlobalRunPlan RunPlan => GlobalRunPlan.For(AllSelectedRows);

    private bool ListCanChange => AppState.Services.Has(ProviderCapabilities.LiveUpdates);

    protected string StartLabel => GlobalRunLabels.StartButton(RunPlan, ListCanChange);

    protected GlobalRunWording Wording => GlobalRunWording.Of(AppState.Services);

    /// <summary>Until the stored summaries are read the page cannot tell a first run from a later one.</summary>
    protected bool KnowsSummaries => _persistedRead is { IsCompleted: true };

    private bool _howItWorksOpen;

    protected bool IsHowItWorksOpen => !HasStatistics || _howItWorksOpen;

    protected void ToggleHowItWorks() => _howItWorksOpen = !_howItWorksOpen;

    protected string LaterRunsText => GlobalPickerGuide.LaterRuns(Wording, AppState.Caches(UserSettings.CacheMessages));

    protected IReadOnlyList<HowItWorksStep> Steps => GlobalPickerGuide.HowItWorks(
        Wording, AppState.Caches(UserSettings.CacheMessages), isFirstRun: !HasStatistics, Estimate,
        AppState.Services.MessengerName);

    protected GlobalPickerTime? Time =>
        GlobalPickerFooter.TimeOf(Estimate, RunPlan, TotalSelectedCount, Wording, AppState.Services.MessengerName);

    protected static string CoverBarClass(GlobalPickerCoverBar? cover) =>
        cover is { HasMessages: true } ? "global-picker-cover-bar" : "global-picker-cover-bar global-picker-cover-bar-empty";

    // The covered part takes the green of a run's summarized chats.
    protected static string CoverStyle(GlobalPickerCoverBar? cover) => string.Create(
        CultureInfo.InvariantCulture,
        $"--global-picker-covered: {GlobalRunColors.Done}; --global-picker-covered-share: {(cover?.CoveredShare ?? 0) * 100:0.##}%;");

    protected async Task StartAsync()
    {
        var selections = Selection.ToSelections(PrivateRows.Concat(GroupRows));
        if (selections.Count == 0)
        {
            await NotifyAsync("Select at least one chat to summarize.", NotificationType.Warning);
            return;
        }

        if (GlobalRunLabels.OnlyChecksForNewMessages(RunPlan, ListCanChange))
        {
            await CheckForNewMessagesAsync();
            return;
        }

        await OnStart.InvokeAsync(selections);
    }

    private readonly GlobalNewMessagesCheck _newMessagesCheck = new();

    protected bool IsCheckingForNewMessages => _newMessagesCheck.IsChecking;

    protected TextElementType? NewMessagesCheckNoteType => _newMessagesCheck.State switch
    {
        NewMessagesCheckState.Checking => TextElementType.Secondary,
        NewMessagesCheckState.UpToDate => TextElementType.Success,
        NewMessagesCheckState.Refused or NewMessagesCheckState.Failed => TextElementType.Warning,
        _ => null,
    };

    protected string? NewMessagesCheckNote => GlobalRunLabels.NewMessagesCheckNote(_newMessagesCheck.State, RunPlan);

    protected string SectionsClass => IsCheckingForNewMessages ? "global-picker-sections global-picker-sections-busy" : "global-picker-sections";

    /// <summary>The verdict comes with the notice that ends the refresh, never from here.</summary>
    private async Task CheckForNewMessagesAsync()
    {
        if (IsCheckingForNewMessages)
            return;

        _newMessagesCheck.Begin(AppState.ConversationsFetchedAtUtc);
        try
        {
            if (!await Orchestrator.RefreshConversationsAsync(AppState))
                _newMessagesCheck.Refuse();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to start the chat-list refresh from the global picker");
            _newMessagesCheck.Fail();
        }
    }

    protected int StaleRowsCount => StaleRows.Count;

    protected string RefreshStaleLabel => $"Refresh {NumberFormat.Quantity(StaleRowsCount, "stale chat")}";

    private IReadOnlyList<GlobalChatPickerRow> StaleRows =>
        [.. PrivateRows.Concat(GroupRows).Where(row => row.SummaryState == GlobalSummaryState.Stale)];

    /// <summary>Ignores the checkboxes; the run classifies each chat, so both staleness kinds are handled.</summary>
    protected async Task RefreshStaleAsync()
    {
        var selections = StaleRows
            .Select(row => new GlobalChatSelection { Kind = row.Kind, Id = row.Id })
            .ToList();
        if (selections.Count == 0)
            return;

        await OnStart.InvokeAsync(selections);
    }
}
