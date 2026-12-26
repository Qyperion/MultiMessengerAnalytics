using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Pages.Global;

/// <summary>Follows the run's ticks alone, so they re-render this line, not the page with its shown tab.</summary>
public class GlobalRunBannerComponent : AppStateComponent
{
    [Parameter] public bool HasSummaries { get; set; }

    /// <summary>Raised when a run starts or ends, never on its ticks.</summary>
    [Parameter] public EventCallback RunStateChanged { get; set; }

    protected override StateTopic SubscribedTopics => StateTopic.GlobalLoading;

    private bool _wasRunning;

    protected GlobalLoadingProgress? Run => AppState.GlobalLoading is { IsRunning: true } run ? run : null;

    protected string? Description => HasSummaries ? "The statistics below update when the run ends." : null;

    public static string Message(GlobalLoadingProgress run) =>
        $"Summarizing your chats — {NumberFormat.Integer(run.DoneChats)} / {NumberFormat.Integer(run.TotalChats)} chats · {NumberFormat.Integer(run.OverallPercent)}%";

    protected override void OnInitialized()
    {
        base.OnInitialized();
        _wasRunning = Run is not null;
    }

    // On the circuit dispatcher, so the was-running transition never races concurrent run ticks.
    protected override void OnSubscribedStateChanged() => DispatchSubscribedStateChange(OnRunChangedAsync);

    private async Task OnRunChangedAsync()
    {
        if (RunStartedOrEnded())
            await RunStateChanged.InvokeAsync();

        await StateHasChangedSafeAsync();
    }

    protected bool RunStartedOrEnded()
    {
        var running = Run is not null;
        if (running == _wasRunning)
            return false;

        _wasRunning = running;
        return true;
    }

    protected void GoToGlobalLoading() => Navigation.NavigateTo(AppRoutes.GlobalLoadingOf(Run));
}
