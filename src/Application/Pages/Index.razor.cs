using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.Application.Pages;

public class IndexComponent : BasicComponent
{
    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    [CascadingParameter]
    protected Task<AuthenticationState>? AuthStateTask { get; set; }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        // A pending sign-in's bootstrap JWT satisfies [Authorize] but loads no data, so it goes back to /login.
        var user = AuthStateTask is { } authStateTask ? (await authStateTask).User : null;
        var target = SessionManager.IsSignInUnfinished(user)
            ? AppRoutes.Login
            : AppRoutes.Dashboard;
        Navigation.NavigateTo(target, forceLoad: false, replace: true);
    }
}
