using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Global;

namespace MultiMessengerAnalytics.Application.Pages.Global;

public class GlobalFirstRunCardComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<GlobalStartFact> Facts { get; set; } = [];

    [Parameter] public EventCallback OnChoose { get; set; }

    /// <summary>Without a handler the card offers no way to put it off.</summary>
    [Parameter] public EventCallback OnNotNow { get; set; }
}
