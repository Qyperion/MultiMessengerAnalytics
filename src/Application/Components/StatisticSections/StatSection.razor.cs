using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.StatisticSections;

public class StatSectionComponent : ComponentBase
{
    [Parameter, EditorRequired] public bool HasData { get; set; }
    [Parameter] public string? EmptyDescription { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
