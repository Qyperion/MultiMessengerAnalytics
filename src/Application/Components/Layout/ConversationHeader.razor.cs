using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Layout;

public class ConversationHeaderComponent : ComponentBase
{
    protected const int AvatarPixels = 56;

    [Parameter] public string? PhotoSrc { get; set; }

    [Parameter] public bool IsSavedMessages { get; set; }

    [Parameter] public string FallbackIcon { get; set; } = ConversationLists.PrivateChats.AvatarIcon;

    [Parameter] public OwnerAvatarPlace OwnerAvatar { get; set; }

    [Parameter] public RenderFragment? TitleContent { get; set; }

    [Parameter] public IReadOnlyList<string> Facts { get; set; } = [];

    /// <summary>After the facts, outside their tags: a link that changes one of them.</summary>
    [Parameter] public RenderFragment? FactsTail { get; set; }

    [Parameter] public RenderFragment? Actions { get; set; }

    /// <summary>The lower part of the same card, under a line: the period filter.</summary>
    [Parameter] public RenderFragment? Below { get; set; }
}
