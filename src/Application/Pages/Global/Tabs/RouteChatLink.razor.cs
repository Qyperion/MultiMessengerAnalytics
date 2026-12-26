using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Global;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

/// <summary>A chat in a table over both scopes, which says a group is one.</summary>
public class RouteChatLinkComponent : ComponentBase
{
    // Framework-set: every table passes its row's chat.
    [Parameter, EditorRequired] public RouteChatCell Chat { get; set; } = default!;

    [Parameter] public int? Count { get; set; }
}
