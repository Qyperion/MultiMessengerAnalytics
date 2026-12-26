using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class TileRowComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<WrappedTile> Tiles { get; set; } = default!;
}
