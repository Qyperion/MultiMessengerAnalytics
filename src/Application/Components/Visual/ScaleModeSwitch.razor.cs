using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ScaleModeSwitchComponent : ComponentBase
{
    protected const string Hint =
        "Log draws the counts on a logarithmic scale, so small buckets stay visible next to large ones. Percent shows " +
        "each bucket's share of the total.";

    [Parameter] public DistributionScaleMode Value { get; set; }

    [Parameter] public EventCallback<DistributionScaleMode> ValueChanged { get; set; }
}
