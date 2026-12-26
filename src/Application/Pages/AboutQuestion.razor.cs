using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Pages;

public class AboutQuestionComponent : ComponentBase
{
    /// <summary>Also the anchor: an address ending in #<c>Id</c> scrolls to the question and opens it.</summary>
    [Parameter, EditorRequired] public string Id { get; set; } = string.Empty;

    [Parameter, EditorRequired] public string Question { get; set; } = string.Empty;

    [Parameter] public RenderFragment? ChildContent { get; set; }
}
