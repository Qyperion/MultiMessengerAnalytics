using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Components;

public class LayoutBasicComponent : LayoutComponentBase
{
    [Inject]
    protected NavigationManager Navigation { get; set; } = default!;

    [Inject]
    protected IUserWrapper UserWrapper { get; set; } = default!;

    [CascadingParameter]
    protected Task<AuthenticationState> AuthStateTask { get; set; } = default!;

    /// <inheritdoc cref="BasicComponent.IsPrerendering"/>
    protected bool IsPrerendering => !RendererInfo.IsInteractive;

    protected async Task<UserPrincipal?> GetUser()
    {
        var authState = await AuthStateTask;
        var user = authState.User;

        return user as UserPrincipal;
    }

    protected async Task<bool> IsAuthenticated()
    {
        var user = await GetUser();
        return user?.Identity?.IsAuthenticated ?? false;
    }

    protected async Task FillWrapper()
    {
        UserWrapper.User = await GetUser();
    }
}
