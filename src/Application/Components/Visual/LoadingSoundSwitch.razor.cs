using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class LoadingSoundSwitchComponent : ComponentBase
{
    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    protected bool IsPlaying { get; set; }

    protected bool OffersSound => AppState.Settings.HasFlag(UserSettings.ShowLoadingExtras);
}
