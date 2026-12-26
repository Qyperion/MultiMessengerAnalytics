using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>Stands where a chart was, for a chart another tab draws.</summary>
public class MovedChartLinkComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;

    [Parameter, EditorRequired] public StatTabLink Link { get; set; } = null!;

    /// <summary>Whom the chart covers, read after "of".</summary>
    [Parameter] public string? Of { get; set; }

    /// <summary>Read after the tab's name, e.g. the steps the chart there offers.</summary>
    [Parameter] public string? After { get; set; }

    protected string Lead => Of is null ? " is on " : $" of {Of} is on ";

    protected string Ending => After is null ? "." : $", {After}.";
}
