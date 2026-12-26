using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

using System.Security.Claims;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>
/// Re-issues the JWT with the preference and mirrors it on the session record, which a resume or an account switch
/// mints the next JWT from.
/// </summary>
public sealed class UserClaimsWriter(
    IJwtService jwtService,
    SignInToken signInToken,
    ISessionManager sessionManager,
    ScopedAppState appState)
{
    // A write awaits the browser between reading the claims and replacing them, so a second preference changed
    // meanwhile would start from the old claims and drop the first.
    private readonly SemaphoreSlim _writing = new(1, 1);

    public Task SaveSettingsAsync() =>
        ReplaceClaimAsync(CustomClaimTypes.UserSettings, appState.Settings.ToClaimValue());

    public Task SetSettingAsync(UserSettings flag, bool on) => SetSettingsAsync(appState.Settings.With(flag, on));

    /// <summary>The circuit reads the new settings at once; a write that fails puts the old ones back, so nothing reads
    /// as saved that was not.</summary>
    public async Task SetSettingsAsync(UserSettings settings)
    {
        var before = appState.Settings;
        appState.Settings = settings;
        try
        {
            await SaveSettingsAsync().ConfigureAwait(true);
        }
        catch
        {
            appState.Settings = before;
            throw;
        }
    }

    /// <param name="value"><see langword="null"/> removes the claim.</param>
    public Task ReplaceClaimAsync(string claimType, string? value) =>
        ReplaceClaimsAsync(new Dictionary<string, string?> { [claimType] = value });

    /// <summary>A <see langword="null"/> value removes its claim.</summary>
    public async Task ReplaceClaimsAsync(IReadOnlyDictionary<string, string?> values)
    {
        await _writing.WaitAsync().ConfigureAwait(true);
        try
        {
            var updatedClaims = appState.UserPrincipal.Claims
                .Where(claim => !values.ContainsKey(claim.Type))
                .Concat(values
                    .Where(value => value.Value is not null)
                    .Select(value => new Claim(value.Key, value.Value!)))
                .ToArray();

            await signInToken.StoreAsync(jwtService.GenerateNewJwt(updatedClaims)).ConfigureAwait(true);

            appState.UserPrincipal = UserPrincipal.FromClaims(updatedClaims);

            if (appState.UserPrincipal.SessionId is { } sessionId)
                sessionManager.SavePreferences(sessionId, updatedClaims);
        }
        finally
        {
            _writing.Release();
        }

        appState.Notifier.StateHasChangedSafe(StateTopic.Settings);
    }
}
