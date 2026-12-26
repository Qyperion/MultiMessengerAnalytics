using Microsoft.AspNetCore.Components.Routing;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Shared;

public class GlobalRunChipComponent : AppStateComponent
{
    protected override StateTopic SubscribedTopics => StateTopic.GlobalLoading;

    protected override void OnInitialized()
    {
        base.OnInitialized();
        Navigation.LocationChanged += OnLocationChanged;
    }

    protected GlobalLoadingProgress? ShownRun =>
        AppState.GlobalLoading is { IsRunning: true } run && !Navigation.IsOnGlobalRunPage ? run : null;

    protected static string PercentLabel(GlobalLoadingProgress run) => $"{NumberFormat.Integer(run.OverallPercent)}%";

    protected static string BarWidth(GlobalLoadingProgress run) =>
        $"{run.OverallPercent.ToString(CultureInfo.InvariantCulture)}%";

    protected static string Hint(GlobalLoadingProgress run) =>
        $"{NumberFormat.Integer(run.DoneChats)} / {NumberFormat.Integer(run.TotalChats)} chats done";

    // Entering or leaving the run page shows or hides the chip with no run tick to re-render it.
    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (AppState.GlobalLoading is { IsRunning: true })
            _ = StateHasChangedSafeAsync();
    }

    public override void Dispose()
    {
        Navigation.LocationChanged -= OnLocationChanged;
        base.Dispose();
    }
}
