using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>A sticker pack by the title the provider gives it: a dash until it comes and where the pack has none, nothing
/// where the provider names no pack.</summary>
public class StickerPackTitleComponent : ComponentBase
{
    [Parameter, EditorRequired] public long SetId { get; set; }

    [Parameter, EditorRequired] public long AccessHash { get; set; }

    // default!: set by the framework before the first render.
    [Inject] protected StickerArt Art { get; set; } = default!;

    protected string? Title { get; private set; }

    private long? _askedSetId;

    protected override async Task OnParametersSetAsync()
    {
        if (_askedSetId == SetId)
            return;

        var setId = SetId;
        _askedSetId = setId;
        Title = null;
        if (!Art.IsOffered)
            return;

        var title = await Art.PackTitleOf(setId, AccessHash);
        if (_askedSetId == setId)
            Title = title;
    }
}
