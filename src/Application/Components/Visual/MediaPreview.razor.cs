using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>A message's photo or video as a small picture; an empty frame until it comes and where it cannot be drawn.</summary>
public class MediaPreviewComponent : ComponentBase
{
    // default!: the caller always supplies it.
    [Parameter, EditorRequired] public MessagePlace Place { get; set; } = default!;

    // default!: set by the framework before the first render.
    [Inject] protected MediaPreviews Previews { get; set; } = default!;

    protected string? Picture { get; private set; }

    private MessagePlace? _asked;

    protected override async Task OnParametersSetAsync()
    {
        if (_asked == Place)
            return;

        var place = Place;
        _asked = place;
        Picture = null;
        if (!Previews.IsOffered)
            return;

        var picture = await Previews.PictureOf(place);
        if (_asked == place)
            Picture = picture;
    }
}
