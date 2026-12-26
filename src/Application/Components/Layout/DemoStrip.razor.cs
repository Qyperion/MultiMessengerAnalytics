using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Components.Layout;

/// <summary>Tells a visitor of the demo what it is; draws nothing in the app itself.</summary>
public class DemoStripComponent : ComponentBase
{
    [Inject]
    protected DemoMode DemoMode { get; set; } = default!;
}
