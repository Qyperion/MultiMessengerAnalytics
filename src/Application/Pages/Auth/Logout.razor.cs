using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class LogoutComponent : LayoutBasicComponent
{
    [Inject]
    protected IJSInvoker JsInvoker { get; set; } = default!;

    [Inject]
    protected IAuthTokenStore AuthTokenStore { get; set; } = default!;

    [Inject]
    protected IDataProviderCacheService DataProviderCacheService { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        var isAuthenticated = await IsAuthenticated();
        if (isAuthenticated)
        {
            await FillWrapper();

            var sessionId = UserWrapper.User?.SessionId;
            if (!string.IsNullOrEmpty(sessionId))
                DataProviderCacheService.RemoveDataProvider(sessionId);
        }

        // Sign-out keeps the persisted sessions for switching back; only "Clear stored data" wipes them.
        await AuthTokenStore.ClearToken();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        await JsInvoker.SetCookie(JwtAuthenticationOptions.CookieName, string.Empty);
        Navigation.NavigateTo(AppRoutes.WithQueryOf(AppRoutes.Login, Navigation.Uri), true);
    }
}
