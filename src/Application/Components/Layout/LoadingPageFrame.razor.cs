using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Layout;

public class LoadingPageFrameComponent : ComponentBase
{
    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    [Parameter, EditorRequired]
    public string ListTitle { get; set; } = string.Empty;

    [Parameter, EditorRequired]
    public string ListRoute { get; set; } = string.Empty;

    /// <summary>Null until the conversation resolves on a cold start.</summary>
    [Parameter]
    public string? Title { get; set; }

    protected IReadOnlyList<PageCrumb> Trail => string.IsNullOrEmpty(Title)
        ? [new(ListTitle, ListRoute)]
        : [new(ListTitle, ListRoute), new(Title)];

    [Parameter]
    public string? PhotoSrc { get; set; }

    [Parameter]
    public bool IsSavedMessages { get; set; }

    protected const int AvatarPixels = 200;

    protected static string AvatarSizeStyle { get; } =
        string.Create(CultureInfo.InvariantCulture, $"--loading-avatar-size: {AvatarPixels}px;");

    /// <summary>AntDesign icon name for a missing photo; null shows a skeleton for a photo still on its way.</summary>
    [Parameter]
    public string? FallbackIcon { get; set; }

    [Parameter, EditorRequired]
    public string Stage { get; set; } = string.Empty;

    [Parameter]
    public string? Count { get; set; }

    [Parameter]
    public double Percent { get; set; }

    [Parameter]
    public bool IsCalculating { get; set; }

    [Parameter]
    public string? FailureHeading { get; set; }

    /// <summary>Set when the load ended in a failure: the frame says so and offers to start it again, or to sign in again
    /// once the messenger ended the session.</summary>
    [Parameter]
    public string? FailureReason { get; set; }

    [Parameter]
    public EventCallback OnRetry { get; set; }

    /// <summary>Set when the loaded lists do not hold the conversation: the frame says so instead of loading.</summary>
    [Parameter]
    public string? NotInListHeading { get; set; }

    [Parameter]
    public IReadOnlyList<DialogListLink> ListsToLookIn { get; set; } = [];

    internal static readonly Dictionary<string, string> ProgressGradient = new()
    {
        { "0%", "#108ee9" },
        { "100%", "#87d068" },
    };

    protected bool ShowsAnimation => AppState.Settings.HasFlag(UserSettings.ShowLoadingExtras);
}
