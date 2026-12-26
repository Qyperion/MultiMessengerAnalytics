using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class SignInBackLinkComponent : ComponentBase
{
    // Framework-set: every step names where the link leads.
    [Parameter, EditorRequired]
    public string Text { get; set; } = default!;

    [Parameter]
    public bool Disabled { get; set; }

    [Parameter]
    public EventCallback OnClick { get; set; }

    protected string Label => $"← {Text}";

    protected Task GoBack() => Disabled ? Task.CompletedTask : OnClick.InvokeAsync();
}
