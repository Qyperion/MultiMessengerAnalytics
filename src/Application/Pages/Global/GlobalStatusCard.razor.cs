using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

namespace MultiMessengerAnalytics.Application.Pages.Global;

/// <summary>Home's card of Global statistics: reads the summaries' counts once, never merges them.</summary>
public class GlobalStatusCardComponent : AppStateComponent
{
    private static readonly IReadOnlyList<DialogKind> Scopes = [DialogKind.Private, DialogKind.Group];

    [Inject]
    protected IGlobalSummaryStore SummaryStore { get; set; } = default!;

    [Inject]
    protected IGlobalChatSelectionStore SelectionStore { get; set; } = default!;

    [Inject]
    protected IWorkflowOrchestrator Orchestrator { get; set; } = default!;

    [Inject]
    protected UserClaimsWriter ClaimsWriter { get; set; } = default!;

    [Inject]
    protected DemoMode DemoMode { get; set; } = default!;

    // No run topic: GlobalRunBanner takes the run's ticks and passes on only its start and end.
    protected override StateTopic SubscribedTopics => StateTopic.Settings | StateTopic.DialogsList | StateTopic.Scouting;

    private IReadOnlyDictionary<DialogKind, IReadOnlyList<StoredChatSummary>>? _stored;
    private GlobalPickerInputs? _pickerInputs;
    private bool _isLoading;
    private bool _scoutsStarted;

    private IReadOnlyDictionary<DialogKind, GlobalFreshness> _freshness = new Dictionary<DialogKind, GlobalFreshness>();

    protected bool CountsNoOneAsOwner => AppState.User is not null && AppState.OwnerUserId is null;

    private bool IsRunning => AppState.GlobalLoading is { IsRunning: true };

    private bool HasSummaries => _stored?.Values.Any(stored => stored.Count > 0) == true;

    /// <summary>Null while nothing is shown: before the summaries are read, mid-run (the banner speaks then) or after
    /// "Not now".</summary>
    protected GlobalStartStage? ShownStage
    {
        get
        {
            if (_stored is null)
                return null;

            var stage = GlobalStartCard.StageOf(IsRunning, HasSummaries);
            return stage != GlobalStartStage.Running
                   && GlobalStartCard.ShowsOnHome(stage, AppState.Settings.HasFlag(UserSettings.HideGlobalStartOnHome))
                ? stage
                : null;
        }
    }

    private GlobalRunWording Wording => GlobalRunWording.Of(AppState.Services);

    protected IReadOnlyList<GlobalStartFact> FirstRunFacts => GlobalStartCard.FirstRunFacts(
        Wording,
        AppState.Caches(UserSettings.CacheMessages),
        GlobalStartCard.FirstRunEstimate(_pickerInputs, AppState, Scopes),
        AppState.Services.MessengerName);

    protected int NewMessagesCount => _freshness.Values.Sum(freshness => freshness.NeedsDownloadCount);

    protected bool OffersUpdate => NewMessagesCount > 0 && !DemoMode.IsOn;

    private int RecomputeCount => _freshness.Values.Sum(freshness => freshness.NeedsRecomputeCount);

    protected bool IsUpToDate => NewMessagesCount == 0 && RecomputeCount == 0;

    protected string StatusLabel => StatusLabelOf(NewMessagesCount, RecomputeCount, Wording.Downloads);

    public static string StatusLabelOf(int newMessagesCount, int recomputeCount, bool downloads) =>
        newMessagesCount == 0 && recomputeCount == 0
            ? GlobalStartCard.UpToDate
            : new GlobalRunWording(downloads).FreshnessSummary(newMessagesCount, recomputeCount);

    protected string CoverageLine => GlobalStartCard.CoverageLine(
        SummaryCountOf(DialogKind.Private),
        SummaryCountOf(DialogKind.Group),
        DateFormat.DayAndTime(AppState.ToDisplayTime(CoverageAsOfUtc)) ?? Placeholder.Missing);

    protected string UpdateIcon => Wording.Downloads ? IconType.Outline.Download : IconType.Outline.Reload;

    private int SummaryCountOf(DialogKind scope) => _stored?.GetValueOrDefault(scope)?.Count ?? 0;

    private DateTime? CoverageAsOfUtc => _stored?.Values
        .SelectMany(stored => stored)
        .Select(item => (DateTime?)item.SummarizedAtUtc)
        .Max();

    /// <summary>The run then opens the statistics of the scope it leaves new: private chats before groups.</summary>
    private DialogKind StatisticsScope => Scopes.FirstOrDefault(scope => SummaryCountOf(scope) > 0, DialogKind.Private);

    protected override async Task OnInitializedAsync()
    {
        // The stores ride the post-auth circuit, not the prerender pass.
        if (IsPrerendering)
            return;

        await LoadAsync();
    }

    // Marshaled onto the circuit dispatcher: the handler replaces the card's reads, which renders read.
    protected override void OnSubscribedStateChanged() => DispatchSubscribedStateChange(async () =>
    {
        await LoadAsync();
        await StateHasChangedSafeAsync();
    });

    // A finished run wrote new summaries; one that starts changes nothing read here.
    protected async Task OnRunStateChangedAsync()
    {
        if (IsRunning)
            return;

        _stored = null;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_stored is not null)
        {
            RecountFreshness();
            return;
        }

        // The summary store rides the post-auth circuit cache; before MainLayout assigns it every call throws.
        if (_isLoading || CountsNoOneAsOwner || AppState.Services.CacheService is not { } cache)
            return;

        _isLoading = true;
        try
        {
            var stored = new Dictionary<DialogKind, IReadOnlyList<StoredChatSummary>>();
            foreach (var scope in Scopes)
                stored[scope] = await Task.Run(() => SummaryStore.GetAll(scope));

            if (stored.Values.All(summaries => summaries.Count == 0) && _pickerInputs is null)
            {
                var cachesMessages = AppState.Caches(UserSettings.CacheMessages);
                _pickerInputs = await Task.Run(() => GlobalPickerInputs.ReadAsync(SelectionStore, cache, cachesMessages));
            }

            _stored = stored;
        }
        catch (Exception ex)
        {
            // The card is a pointer to another page; a failed read leaves it out instead of taking Home down.
            Log.Warning(ex, "Failed to read the Global summaries for Home");
        }
        finally
        {
            _isLoading = false;
        }

        RecountFreshness();
        await StartScoutsForTheEstimateAsync();
    }

    private void RecountFreshness()
    {
        if (_stored is null)
            return;

        _freshness = Scopes.ToDictionary(scope => scope, scope => GlobalScopeCache.FreshnessOf(_stored[scope], scope, AppState));
    }

    // The first run's estimate counts every chat's messages, which only the scouts tell, as on the Global page.
    private async Task StartScoutsForTheEstimateAsync()
    {
        if (_scoutsStarted || ShownStage != GlobalStartStage.NotSummarized)
            return;

        _scoutsStarted = true;
        await Orchestrator.StartDialogScoutingAsync(AppState);
        await Orchestrator.StartGroupScoutingAsync(AppState);
    }

    protected void ChooseChats() => Navigation.NavigateTo(AppRoutes.GlobalLoading);

    protected void OpenStatistics() => Navigation.NavigateTo(AppRoutes.GlobalStatisticsFor(StatisticsScope));

    protected Task PutOffAsync() =>
        SavePreferenceAsync(() => ClaimsWriter.SetSettingAsync(UserSettings.HideGlobalStartOnHome, true), "the setting");

    /// <summary>What the freshness banner's Refresh starts, over both scopes at once.</summary>
    protected async Task UpdateAsync()
    {
        var newMessages = _freshness.Values.SelectMany(freshness => freshness.NeedsDownload).ToList();
        if (newMessages.Count == 0)
            return;

        var scope = Scopes.FirstOrDefault(kind => _freshness[kind].NeedsDownloadCount > 0, DialogKind.Private);
        try
        {
            await Orchestrator.StartGlobalLoadingAsync(AppState, newMessages, recomputeOnly: false, openedFromScope: scope);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to start the global run from Home");
            await NotifyAsync(GlobalRunLabels.StartFailed, NotificationType.Error);
            return;
        }

        Navigation.NavigateTo(AppRoutes.GlobalLoadingFor(scope));
    }
}
