using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Account;

/// <summary>Stands where a page the visitor may not see would be, and leads to <paramref name="address"/>.</summary>
public abstract class RedirectComponent(string address) : ComponentBase
{
    [Inject]
    protected NavigationManager NavigationManager { get; set; } = default!;

    [CascadingParameter]
    protected HttpContext? HttpContext { get; set; }

    private readonly DeferredRedirect _redirect = new();

    protected override void OnInitialized() => _redirect.Request(HttpContext, address);

    protected override void OnAfterRender(bool firstRender) => _redirect.OnAfterFirstRender(NavigationManager, firstRender);
}
