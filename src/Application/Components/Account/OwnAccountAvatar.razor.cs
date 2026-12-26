using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;

namespace MultiMessengerAnalytics.Application.Components.Account;

/// <summary>The signed-in account's avatar, apart from the page around it: the photo arrives after the first render,
/// and only this redraws for it.</summary>
public class OwnAccountAvatarComponent : AppStateComponent
{
    [Parameter, EditorRequired] public int Pixels { get; set; }

    protected override StateTopic SubscribedTopics => StateTopic.Session;

    protected string? PhotoSrc => AppState.User?.Photo?.PhotoSrc;

    protected string Name => AppState.User?.FullName ?? string.Empty;
}
