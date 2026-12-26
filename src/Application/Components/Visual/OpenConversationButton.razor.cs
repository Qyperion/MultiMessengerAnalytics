using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class OpenConversationButtonComponent : ComponentBase
{
    [Parameter, EditorRequired] public EventCallback OnClick { get; set; }

    protected const string OpenActionTitle = "Open";
}
