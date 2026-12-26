using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using Serilog;

namespace MultiMessengerAnalytics.Application.Pages.Global;

/// <summary>Keeps what outlives the picker and run views: which shows, the filters, the auto-open countdown.</summary>
public class GlobalLoadingComponent : AppStateComponent
{
    [Inject]
    protected IWorkflowOrchestrator Orchestrator { get; set; } = default!;

    [Inject]
    protected UserClaimsWriter ClaimsWriter { get; set; } = default!;

    // DialogsList and Scouting bring the photos of the run's chats.
    protected override StateTopic SubscribedTopics =>
        StateTopic.GlobalLoading | StateTopic.DialogsList | StateTopic.Scouting;

    private bool _backToSelection;

    // The starts set it too: a run started here may finish before the first notice is dispatched. Only an observed
    // finish of this very run opens the statistics.
    private GlobalLoadingProgress? _seenRunning;
    private CancellationTokenSource? _autoOpen;

    protected string? PrivateFilter { get; set; }
    protected string? GroupFilter { get; set; }

    protected GlobalLoadingProgress? RunProgress => AppState.GlobalLoading;

    // A running pass names the tab by its progress, so it reads from the taskbar.
    protected string PageName => RunProgress is { IsRunning: true } running
        ? $"{(int)running.OverallPercent}% · Summarizing"
        : "Global statistics";

    protected string StatisticsRoute => AppRoutes.WithQueryOf(AppRoutes.GlobalStatistics, Navigation.Uri);

    protected bool IsRunningView => RunProgress is { IsRunning: true };
    protected bool IsCompletedView => RunProgress is { IsRunning: false } && !_backToSelection;
    protected bool IsPickerView => !IsRunningView && !IsCompletedView;

    protected override async Task OnInitializedAsync()
    {
        if (IsPrerendering)
            return;

        // A fresh navigation here means the user came to manage chats, not to reread a finished run's report.
        _backToSelection = RunProgress is { IsRunning: false };
        _seenRunning = RunProgress is { IsRunning: true } running ? running : null;

        // Counts and staleness come from scouting; a circuit landing here first would otherwise count forever.
        await Orchestrator.StartDialogScoutingAsync(AppState);
        await Orchestrator.StartGroupScoutingAsync(AppState);
    }

    // On the circuit dispatcher: the handler starts the countdown that renders read.
    protected override void OnSubscribedStateChanged() => DispatchSubscribedStateChange(OnSubscribedStateChangedAsync);

    private async Task OnSubscribedStateChangedAsync()
    {
        if (RunProgress is { IsRunning: true } running)
        {
            _seenRunning = running;
        }
        else if (_seenRunning is not null)
        {
            var finished = GlobalLoadingProgress.FinishedOf(_seenRunning, RunProgress);
            _seenRunning = null;
            if (finished is not null && OpensStatisticsWhenDone(finished, OpenStatisticsWhenDone))
                StartAutoOpen(AppRoutes.GlobalStatisticsAfterRun(finished));
        }

        await StateHasChangedSafeAsync();
    }

    protected async Task StartRunAsync(IReadOnlyList<GlobalChatSelection> selections)
    {
        StopAutoOpen();
        var backToSelection = _backToSelection;
        _backToSelection = false;
        // A resume or retry on an address without a scope keeps the scope of the run it continues.
        var openedFromScope = AppRoutes.GlobalScopeIn(Navigation.Uri) ?? RunProgress?.OpenedFromScope;
        try
        {
            if (await Orchestrator.StartGlobalLoadingAsync(AppState, selections, openedFromScope: openedFromScope))
                _seenRunning = RunProgress;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to start the global run");
            _backToSelection = backToSelection;
            await NotifyAsync(GlobalRunLabels.StartFailed, NotificationType.Error);
        }
    }

    protected void BackToSelection()
    {
        StopAutoOpen();
        _backToSelection = true;
    }

    protected bool OpenStatisticsWhenDone => !AppState.Settings.HasFlag(UserSettings.StayOnFinishedGlobalRun);

    protected async Task OnOpenStatisticsWhenDoneChanged(bool open)
    {
        if (!open)
            StopAutoOpen();

        await SavePreferenceAsync(() => ClaimsWriter.SetSettingAsync(UserSettings.StayOnFinishedGlobalRun, !open), "the setting");
    }

    /// <summary>Only a clean finish leaves: a stopped run offers its resume and a failed chat its retry here.</summary>
    protected static bool OpensStatisticsWhenDone(GlobalLoadingProgress run, bool openWhenDone) =>
        openWhenDone && !run.IsRunning && !run.WasCancelled && !run.HasFailures;

    private const int AutoOpenDelaySeconds = 3;

    protected int? AutoOpenSecondsLeft { get; private set; }

    private void StartAutoOpen(string route)
    {
        StopAutoOpen();
        _autoOpen = new CancellationTokenSource();
        AutoOpenSecondsLeft = AutoOpenDelaySeconds;
        _ = CountDownAsync(route, _autoOpen.Token);
    }

    private async Task CountDownAsync(string route, CancellationToken cancellationToken)
    {
        try
        {
            while (AutoOpenSecondsLeft is > 0)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                AutoOpenSecondsLeft--;
                if (AutoOpenSecondsLeft == 0)
                {
                    await InvokeAsync(() => Navigation.NavigateTo(route));
                    return;
                }

                await StateHasChangedSafeAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // "Stay here", the box unchecked, a new run, or the page left.
        }
    }

    protected void StopAutoOpen()
    {
        _autoOpen?.Cancel();
        _autoOpen?.Dispose();
        _autoOpen = null;
        AutoOpenSecondsLeft = null;
    }

    public override void Dispose()
    {
        StopAutoOpen();
        base.Dispose();
    }
}
