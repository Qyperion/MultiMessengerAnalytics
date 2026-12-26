using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Pages.Global;

public class StaleChatListComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;

    [Parameter, EditorRequired] public IReadOnlyList<string> Names { get; set; } = [];

    [Parameter, EditorRequired] public int Cap { get; set; }

    [Parameter] public string? Hint { get; set; }
}
