using Microsoft.AspNetCore.Components;

using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class TextWithIconComponent : ComponentBase
{
    [Parameter] public Icon? Icon { get; set; }

    [Parameter] public string? Text { get; set; }

    [Parameter] public int? Level { get; set; }
}
