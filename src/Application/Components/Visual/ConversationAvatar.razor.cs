using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

using OneOf;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ConversationAvatarComponent : ComponentBase
{
    [Parameter] public string? PhotoSrc { get; set; }

    [Parameter] public bool IsSavedMessages { get; set; }

    [Parameter] public string FallbackIcon { get; set; } = ConversationLists.PrivateChats.AvatarIcon;

    [Parameter] public int? Pixels { get; set; }

    protected OneOf<AvatarSize, string> Size =>
        Pixels is { } pixels ? pixels.ToString(CultureInfo.InvariantCulture) : AvatarSize.Default;

    protected int SavedMessagesPixels => Pixels ?? SavedMessagesAvatarComponent.DefaultPixels;
}
