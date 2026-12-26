using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class NightAxisComponent : ComponentBase
{
    // Smaller than on a day's axis: several nights share the slide.
    protected const int DotPixels = 12;

    [Parameter, EditorRequired] public IReadOnlyList<WrappedNight> Nights { get; set; } = default!;

    [Parameter, EditorRequired] public TimeSpan End { get; set; }
}
