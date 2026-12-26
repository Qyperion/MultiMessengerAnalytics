using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Settings;

/// <summary>Draws nothing in a demo, which has no Settings.</summary>
public class SettingsLinkComponent : ComponentBase
{
    [Inject]
    protected DemoMode DemoMode { get; set; } = default!;

    /// <summary>What sets the link apart from the words before it, there only when the link is.</summary>
    [Parameter] public string? Before { get; set; }

    [Parameter] public string Text { get; set; } = "Change in Settings";

    [Parameter] public string Href { get; set; } = AppRoutes.StatisticsSettings;
}
