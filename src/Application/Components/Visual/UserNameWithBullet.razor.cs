using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class UserNameWithBulletComponent : ComponentBase
{
    [Parameter] public string? Color { get; set; }
    [Parameter] public string? Name { get; set; }

    [Parameter] public string? MemberId { get; set; }
}
