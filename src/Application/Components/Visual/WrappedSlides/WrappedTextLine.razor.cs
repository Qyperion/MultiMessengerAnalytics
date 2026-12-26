using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class WrappedTextLineComponent : ComponentBase
{
    [Parameter, EditorRequired] public WrappedText Text { get; set; } = default!;

    public static string? ToneClass(WrappedTone tone) => tone switch
    {
        WrappedTone.Owner => "wrapped-tone-owner",
        WrappedTone.Partner => "wrapped-tone-partner",
        WrappedTone.Peak => "wrapped-tone-peak",
        WrappedTone.Strong => "wrapped-tone-strong",
        WrappedTone.Member => "wrapped-tone-member",
        _ => null,
    };

    protected static string? ColorStyle(WrappedTextPart part) => part.Color is { } color ? $"color: {color};" : null;
}
