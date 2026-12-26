using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class InMemorySessionStore(params SessionInfo[] sessions) : ISessionStore
{
    private readonly Dictionary<string, SessionInfo> _sessions = sessions.ToDictionary(session => session.SessionId);

    public static InMemorySessionStore Of(params string[] sessionIds) =>
        new([.. sessionIds.Select(id => new SessionInfo { SessionId = id })]);

    public IReadOnlyList<SessionInfo> List() => _sessions.Values.OrderByDescending(session => session.LastUsedAt).ToList();
    public SessionInfo? Get(string sessionId) => _sessions.GetValueOrDefault(sessionId);
    public void Upsert(SessionInfo session) => _sessions[session.SessionId] = session;
    public void Remove(string sessionId) => _sessions.Remove(sessionId);
}
