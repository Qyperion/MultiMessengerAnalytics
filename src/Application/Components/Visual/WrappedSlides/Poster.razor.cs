using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class PosterComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    [Parameter, EditorRequired] public int Year { get; set; }

    /// <summary>Up to six, three to a row.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<WrappedTile> Facts { get; set; } = default!;

    [Parameter] public RenderFragment? Badge { get; set; }

    [Parameter] public string? BackHref { get; set; }
    [Parameter] public EventCallback OnReplay { get; set; }
    [Parameter] public string? OtherYearHref { get; set; }

    [Parameter] public string? OtherYearLabel { get; set; }
}
