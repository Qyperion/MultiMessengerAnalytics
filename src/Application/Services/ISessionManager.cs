using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Security.Claims;

namespace MultiMessengerAnalytics.Application.Services;

public interface ISessionManager
{
    IReadOnlyList<SessionInfo> ListSessions();

    /// <summary>Finalized only, one per account: duplicates collapse to the most recently used one.</summary>
    IReadOnlyList<SessionInfo> ListResumableSessions();

    /// <summary>Not active until <see cref="FinalizeLogin"/>.</summary>
    Task<SessionInfo> CreatePendingSession(string providerName);

    /// <summary>Returns the JWT; <paramref name="timeZone"/> holds only until the user saves a zone.</summary>
    Task<string> ActivateSession(string sessionId, TimeZoneInfo timeZone);

    /// <summary>A sign-in of an account that already has a session joins it: that session keeps its data and
    /// preferences, the new one is deleted, and the returned JWT is the earlier session's.</summary>
    /// <param name="dataEndsAtUtc">For a sign-in that imported a snapshot: when its newest message was sent.</param>
    Task<string> FinalizeLogin(string sessionId, DtoUser authedUser, TimeZoneInfo timeZone, DateTime? dataEndsAtUtc = null);

    SessionInfo? GetSession(string sessionId);

    /// <summary>Every later activation of the session restores the preferences from here.</summary>
    void SavePreferences(string sessionId, IEnumerable<Claim> claims);

    void CompleteFirstSetup(string sessionId);

    /// <summary>For a session whose snapshot a newer import replaced: its owner as the corpus now tells it, and when
    /// the newest message it holds was sent.</summary>
    void SaveImport(string sessionId, DtoUser owner, DateTime? dataEndsAtUtc);

    /// <summary>Also deletes every cache row of the session and its cached provider.</summary>
    Task DeleteSession(string sessionId);
}
