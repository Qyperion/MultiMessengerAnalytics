using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Layout;

public class PageHeadingComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    [Parameter] public string? Facts { get; set; }

    [Parameter] public RenderFragment? Actions { get; set; }

    /// <summary>The crumbs after Home; given, the heading also names the browser tab after its title.</summary>
    [Parameter] public IReadOnlyList<PageCrumb>? Trail { get; set; }
}
