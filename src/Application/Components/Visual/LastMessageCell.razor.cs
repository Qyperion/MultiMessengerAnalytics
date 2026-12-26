using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class LastMessageCellComponent : ComponentBase
{
    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    /// <summary>In UTC; the cell shows the day in the session's zone.</summary>
    [Parameter]
    public DateTime? Date { get; set; }
}
