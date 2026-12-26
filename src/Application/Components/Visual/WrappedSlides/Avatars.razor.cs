using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class AvatarsComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<WrappedAvatar> Avatars { get; set; } = default!;

    protected static string AvatarStyle(WrappedAvatar avatar) => $"background: {avatar.Color};";
}
