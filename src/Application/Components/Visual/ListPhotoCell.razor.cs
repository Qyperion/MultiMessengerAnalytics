using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ListPhotoCellComponent : ComponentBase
{
    // AntDesign's large avatar.
    protected const int LargeAvatarPixels = 40;

    [Parameter]
    public string? PhotoSrc { get; set; }

    [Parameter]
    public bool IsSavedMessages { get; set; }

    /// <summary>While photos load, a missing one shows a placeholder for the photo still on its way.</summary>
    [Parameter]
    public bool IsLoading { get; set; }

    /// <summary>An AntDesign icon name.</summary>
    [Parameter]
    public string FallbackIcon { get; set; } = ConversationLists.PrivateChats.AvatarIcon;

    /// <summary>AntDesign's default avatar instead of the large one of a list row.</summary>
    [Parameter]
    public bool IsCompact { get; set; }

    protected AvatarSize AvatarSizeName => IsCompact ? AvatarSize.Default : AvatarSize.Large;

    protected SkeletonElementSize SkeletonSizeName => IsCompact ? SkeletonElementSize.Default : SkeletonElementSize.Large;

    protected int SavedMessagesPixels => IsCompact ? SavedMessagesAvatarComponent.DefaultPixels : LargeAvatarPixels;
}
