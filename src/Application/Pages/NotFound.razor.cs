using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.Application.Pages;

/// <summary>Picks its layout itself: the sign-in landing's layout would send a signed-in user on to Home.</summary>
public class NotFoundComponent : ComponentBase
{
    protected const string Title = "Page not found";
    protected const string Heading = "404 — " + Title;
    protected const string Explanation = "Sorry, there's nothing at this address.";
    protected const string GoToHome = "Go to Home";

    protected const string GoToSignIn = "Go to sign in";

    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    [Inject]
    private IJSInvoker JsInvoker { get; set; } = default!;

    [CascadingParameter]
    protected Task<AuthenticationState>? AuthStateTask { get; set; }

    protected bool? IsSignedIn { get; private set; }

    protected override async Task OnInitializedAsync()
    {
        var user = AuthStateTask is { } authStateTask ? (await authStateTask).User : null;
        IsSignedIn = SessionManager.IsSignedIn(user);
    }

    protected Task GoBackAsync() => JsInvoker.GoBack();
}
