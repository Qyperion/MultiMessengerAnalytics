using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>A messenger's logo, or the import glyph for a way in that has none.</summary>
public class MessengerMarkComponent : ComponentBase
{
    [Parameter] public string? ImageSrc { get; set; }
}
