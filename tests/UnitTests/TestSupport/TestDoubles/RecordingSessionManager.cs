using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Globalization;
using System.Security.Claims;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class RecordingSessionManager : ISessionManager
{
    public Dictionary<string, IReadOnlyList<Claim>> SavedClaims { get; } = [];
    public List<string> CompletedFirstSetups { get; } = [];
    public List<string> DeletedSessions { get; } = [];
    public List<SessionInfo> Sessions { get; } = [];
    public bool FailsToDelete { get; init; }

    /// <summary>What a deletion waits for.</summary>
    public Task Deletion { get; init; } = Task.CompletedTask;

    private int _pendingSessionsCreated;

    public IReadOnlyList<SessionInfo> ListSessions() => Sessions.ToList();

    public IReadOnlyList<SessionInfo> ListResumableSessions() => Sessions.Where(session => !session.IsPending).ToList();
    public SessionInfo? GetSession(string sessionId) => Sessions.FirstOrDefault(session => session.SessionId == sessionId);

    public Task<SessionInfo> CreatePendingSession(string providerName)
    {
        var session = new SessionInfo
        {
            SessionId = string.Create(CultureInfo.InvariantCulture, $"pending-{++_pendingSessionsCreated}"),
            ProviderName = providerName,
            IsPending = true,
        };
        Sessions.Add(session);
        return Task.FromResult(session);
    }

    public Task<string> ActivateSession(string sessionId, TimeZoneInfo timeZone) => Task.FromResult($"jwt-{sessionId}");
    public List<(string SessionId, DtoUser User, DateTime? DataEndsAtUtc)> FinalizedLogins { get; } = [];

    public Task<string> FinalizeLogin(string sessionId, DtoUser authedUser, TimeZoneInfo timeZone, DateTime? dataEndsAtUtc = null)
    {
        FinalizedLogins.Add((sessionId, authedUser, dataEndsAtUtc));
        if (GetSession(sessionId) is { } session)
            session.IsPending = false;

        return Task.FromResult($"jwt-{sessionId}");
    }

    public void SavePreferences(string sessionId, IEnumerable<Claim> claims) => SavedClaims[sessionId] = claims.ToList();

    public void CompleteFirstSetup(string sessionId) => CompletedFirstSetups.Add(sessionId);

    public Dictionary<string, (DtoUser Owner, DateTime? DataEndsAt)> SavedImports { get; } = [];

    public void SaveImport(string sessionId, DtoUser owner, DateTime? dataEndsAtUtc) => SavedImports[sessionId] = (owner, dataEndsAtUtc);

    public Task DeleteSession(string sessionId)
    {
        if (FailsToDelete)
            throw new IOException("The cache is locked.");

        DeletedSessions.Add(sessionId);
        Sessions.RemoveAll(session => session.SessionId == sessionId);
        return Deletion;
    }
}
