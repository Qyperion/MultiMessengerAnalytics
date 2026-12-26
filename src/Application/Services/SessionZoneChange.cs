using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>For a provider whose source carries no zone, the zone the session shows time in is also the one its data
/// was read in: a new zone reads that data anew before it is saved, so no screen shows times read in the old one.</summary>
public sealed class SessionZoneChange(ISessionManager sessionManager, ScopedAppState appState)
{
    /// <summary>Leaves the data as it was when it fails.</summary>
    /// <returns>Whether the data changed, after which every chat and list on screen holds the old times.</returns>
    public async Task<bool> ReadDataInAsync(TimeZoneInfo to)
    {
        if (appState.Services.DataProvider is not { } provider || provider is not IProviderZoneChange zoneChange)
            return false;

        var changes = await zoneChange.ChangeZoneAsync(to).ConfigureAwait(true);
        if (changes.Updated.Count == 0)
            return false;

        sessionManager.SaveImport(appState.SessionId, await provider.GetUserInfo().ConfigureAwait(true), changes.DataEndsAtUtc);
        return true;
    }
}
