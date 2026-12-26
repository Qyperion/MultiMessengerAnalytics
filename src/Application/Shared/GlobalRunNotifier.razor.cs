using AntDesign;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Shared;

/// <summary>No toast on the run page, which shows the completion itself, nor for a stop, the user's own act.</summary>
public class GlobalRunNotifierComponent : AppStateComponent
{
    private const string CompletionToastKey = "global-run-finished";

    // Twice a plain toast's time: it carries the button to the statistics of a run that may have finished unwatched.
    private const double CompletionToastSeconds = 10;

    private GlobalLoadingProgress? _seenRunning;

    protected override StateTopic SubscribedTopics => StateTopic.GlobalLoading;

    // On the circuit dispatcher, so the was-running transition never races concurrent run ticks.
    protected override void OnSubscribedStateChanged() => DispatchSubscribedStateChange(HandleRunTransitionAsync);

    private Task HandleRunTransitionAsync()
    {
        var progress = AppState.GlobalLoading;

        if (GlobalLoadingProgress.FinishedOf(_seenRunning, progress) is { WasCancelled: false } finished && !Navigation.IsOnGlobalRunPage)
            ShowCompletionToast(finished);

        _seenRunning = progress is { IsRunning: true } ? progress : null;
        // Renders nothing, so no StateHasChanged.
        return Task.CompletedTask;
    }

    private void ShowCompletionToast(GlobalLoadingProgress progress) =>
        OpenNotification(new NotificationConfig
        {
            Key = CompletionToastKey,
            Message = "Global summary finished",
            Description = GlobalRunLabels.Outcome(progress),
            NotificationType = progress.HasFailures ? NotificationType.Warning : NotificationType.Success,
            Duration = CompletionToastSeconds,
            Btn = OpenStatisticsButton(AppRoutes.GlobalStatisticsAfterRun(progress)),
        });

    private RenderFragment OpenStatisticsButton(string route)
    {
        var onClick = EventCallback.Factory.Create<MouseEventArgs>(this, () => OpenStatisticsAsync(route));
        return builder =>
        {
            builder.OpenComponent<Button>(0);
            builder.AddComponentParameter(1, nameof(Button.Type), ButtonType.Primary);
            builder.AddComponentParameter(2, nameof(Button.Size), ButtonSize.Small);
            builder.AddComponentParameter(3, nameof(Button.OnClick), onClick);
            builder.AddComponentParameter(4, nameof(Button.ChildContent), (RenderFragment)(content => content.AddContent(0, "Open statistics")));
            builder.CloseComponent();
        };
    }

    private async Task OpenStatisticsAsync(string route)
    {
        await NotificationService.Close(CompletionToastKey);
        Navigation.NavigateTo(route);
    }
}
