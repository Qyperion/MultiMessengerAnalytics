using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class SignInSubmitButtonComponent : ComponentBase
{
    // Framework-set: every step names its action.
    [Parameter, EditorRequired]
    public string Text { get; set; } = default!;

    [Parameter]
    public bool Loading { get; set; }

    [Parameter]
    public EventCallback OnSubmit { get; set; }
}
