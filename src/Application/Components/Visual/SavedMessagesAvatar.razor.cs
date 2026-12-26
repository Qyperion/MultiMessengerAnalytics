using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class SavedMessagesAvatarComponent : ComponentBase
{
    /// <summary>AntDesign's default avatar size.</summary>
    public const int DefaultPixels = 32;

    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    [Parameter]
    public int Pixels { get; set; } = DefaultPixels;

    protected string ChatName => AppState.Services.OwnChatName;

    protected string SizeStyle =>
        string.Create(CultureInfo.InvariantCulture, $"width: {Pixels}px; height: {Pixels}px; font-size: {Pixels / 2}px;");
}
