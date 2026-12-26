using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Components.Layout;

/// <summary>One view for the whole session, so it stands in the top bar of every page, also where nothing has tabs.</summary>
public class ViewModeSwitchComponent : AppStateComponent
{
    protected const string Hint = "Simple shows the main tabs. Full shows every tab.";

    [Inject]
    protected UserClaimsWriter ClaimsWriter { get; set; } = default!;

    protected override StateTopic SubscribedTopics => StateTopic.Settings;

    protected bool IsSimpleView => AppState.Settings.HasFlag(UserSettings.SimpleView);

    protected async Task OnViewChangedAsync(bool isSimpleView)
    {
        if (isSimpleView == IsSimpleView)
            return;

        await SavePreferenceAsync(() => ClaimsWriter.SetSettingAsync(UserSettings.SimpleView, isSimpleView), "the statistics view");

        // Presentation only: an open statistics page re-reads the flag without computing its analysis again.
        AppState.Notifier.StateHasChangedSafe(StateTopic.Statistics);
    }
}
