using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class HelpHintComponent : ComponentBase
{
    // AntDesign's 250 px tooltip turns a paragraph-long hint into a tall narrow column that can run off the screen.
    private const int WideFromLength = 160;

    [Parameter] public string? Text { get; set; }

    [Parameter] public string? SettingsHref { get; set; }

    protected string? OverlayClass => Text is { Length: >= WideFromLength } ? "help-hint-tooltip--wide" : null;
}
