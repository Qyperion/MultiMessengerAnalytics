using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>A chart and the table of its few rows in one full-width card, the table under the chart: side by side, a
/// table of two rows would leave its half of the row empty.</summary>
public class ChartWithTableCardComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;

    [Parameter] public RenderFragment? Extra { get; set; }

    /// <summary>The chart.</summary>
    [Parameter, EditorRequired] public RenderFragment ChildContent { get; set; } = default!;

    [Parameter, EditorRequired] public string TableTitle { get; set; } = string.Empty;

    [Parameter] public string? TableNote { get; set; }

    [Parameter, EditorRequired] public RenderFragment Table { get; set; } = default!;
}
