using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class ChatListRefreshNoteComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Note { get; set; } = string.Empty;

    [Parameter] public bool IsRefreshing { get; set; }

    /// <summary>The refresh replaces the arrays every scout iterates, so it waits for them all.</summary>
    [Parameter] public bool IsBlocked { get; set; }

    [Parameter] public EventCallback OnRefresh { get; set; }

    [Parameter] public string? Class { get; set; }
}
