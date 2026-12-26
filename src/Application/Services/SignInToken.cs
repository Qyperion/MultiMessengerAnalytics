using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>The Web host authenticates from the cookie, the desktop host from the token store.</summary>
public sealed class SignInToken(IJSInvoker jsInvoker, IAuthTokenStore authTokenStore)
{
    public async Task StoreAsync(string jwt)
    {
        await jsInvoker.SetCookie(JwtAuthenticationOptions.CookieName, jwt).ConfigureAwait(true);
        await authTokenStore.StoreToken(jwt).ConfigureAwait(false);
    }

    public async Task ForgetAsync()
    {
        await jsInvoker.SetCookie(JwtAuthenticationOptions.CookieName, string.Empty).ConfigureAwait(true);
        await authTokenStore.ClearToken().ConfigureAwait(false);
    }
}
