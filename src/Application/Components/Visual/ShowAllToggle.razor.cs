using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ShowAllToggleComponent : ComponentBase
{
    [Parameter] public bool Expanded { get; set; }

    [Parameter] public EventCallback<bool> ExpandedChanged { get; set; }

    [Parameter, EditorRequired] public int TotalCount { get; set; }

    [Parameter, EditorRequired] public int CollapsedCount { get; set; }

    /// <summary>Plural: "members", "pairs".</summary>
    [Parameter, EditorRequired] public string Noun { get; set; } = "";

    protected string Label => Expanded
        ? $"Show top {NumberFormat.Integer(CollapsedCount)}"
        : $"Show all {NumberFormat.Integer(TotalCount)} {Noun}";

    protected Task Toggle() => ExpandedChanged.InvokeAsync(!Expanded);
}
