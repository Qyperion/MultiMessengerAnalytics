using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class MembersCountCellComponent : ComponentBase
{
    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    /// <summary>Null for a group or a channel whose messenger reports no count.</summary>
    [Parameter]
    public int? Count { get; set; }

    /// <summary>What a missing count says of itself; left out for a group's members.</summary>
    [Parameter]
    public string? UnreportedHint { get; set; }
}
