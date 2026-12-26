using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

using Serilog;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>Navigates with a full reload so every circuit service starts from the new sign-in.</summary>
public sealed class AccountSession(
    ISessionManager sessionManager,
    SignInToken signInToken,
    NavigationManager navigation)
{
    public async Task ActivateAsync(string sessionId, TimeZoneInfo timeZone) =>
        await signInToken.StoreAsync(await sessionManager.ActivateSession(sessionId, timeZone).ConfigureAwait(true)).ConfigureAwait(false);

    public async Task SwitchToAsync(string sessionId, TimeZoneInfo timeZone) =>
        await SignInAsync(await sessionManager.ActivateSession(sessionId, timeZone).ConfigureAwait(true)).ConfigureAwait(false);

    public async Task SignInAsync(string jwt)
    {
        await signInToken.StoreAsync(jwt).ConfigureAwait(true);
        navigation.NavigateTo(AppRoutes.Dashboard, forceLoad: true);
    }

    public async Task<bool> TryRemoveAccountAsync(string sessionId, bool isSignedInHere)
    {
        try
        {
            await sessionManager.DeleteSession(sessionId).ConfigureAwait(true);
            if (isSignedInHere)
                await SignOutAsync().ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to delete the data of session {SessionId}", sessionId);
            return false;
        }
    }

    /// <summary>Keeps the session, its data and provider sign-in, so "Continue as" brings the account back.</summary>
    public Task SignOutAsync() => LeaveForAsync(AppRoutes.Login);

    public Task SignInWithAnotherAccountAsync() => LeaveForAsync(AppRoutes.LoginWithAnotherAccount);

    private async Task LeaveForAsync(string loginRoute)
    {
        await ForgetSignInAsync().ConfigureAwait(true);
        navigation.NavigateTo(loginRoute, forceLoad: true);
    }

    public Task ForgetSignInAsync() => signInToken.ForgetAsync();
}
