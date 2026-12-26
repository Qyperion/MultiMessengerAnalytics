using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>A sticker as the provider draws it; until it comes, and where it cannot be drawn, the content given in
/// its place.</summary>
public class StickerPictureComponent : ComponentBase
{
    [Parameter, EditorRequired] public long StickerId { get; set; }

    // default!: the caller always supplies it.
    [Parameter, EditorRequired] public MessagePlace Place { get; set; } = default!;

    [Parameter] public string Alt { get; set; } = string.Empty;

    /// <summary>The size of a table row's picture instead of a message's.</summary>
    [Parameter] public bool Small { get; set; }

    protected string CssClass => Small ? "sticker sticker--small" : "sticker";

    [Parameter] public RenderFragment? ChildContent { get; set; }

    // default!: set by the framework before the first render.
    [Inject] protected StickerArt Art { get; set; } = default!;

    protected string? Picture { get; private set; }

    private long? _askedStickerId;

    protected override async Task OnParametersSetAsync()
    {
        if (_askedStickerId == StickerId)
            return;

        var stickerId = StickerId;
        _askedStickerId = stickerId;
        Picture = null;
        if (!Art.IsOffered)
            return;

        var picture = await Art.PictureOf(stickerId, Place);
        if (_askedStickerId == stickerId)
            Picture = picture;
    }
}
