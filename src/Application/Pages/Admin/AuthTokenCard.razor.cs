using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Pages.Admin;

public class AuthTokenCardComponent : ComponentBase
{
    [Parameter]
    public bool IsLoading { get; set; }

    [Parameter]
    public string? Token { get; set; }
}
