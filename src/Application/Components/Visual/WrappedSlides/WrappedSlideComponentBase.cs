using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public abstract class WrappedSlideComponentBase : ComponentBase
{
    [Parameter, EditorRequired] public WrappedSlideData Slide { get; set; } = default!;
}

/// <summary>Only these take the deck's links, so a new deck re-renders only them.</summary>
public abstract class WrappedSlideWithLinksComponentBase : WrappedSlideComponentBase
{
    [CascadingParameter] public WrappedDeckLinks? Links { get; set; }
}
