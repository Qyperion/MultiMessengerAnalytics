using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Infrastructure.Auth.Services;

public interface ISessionStore
{
    IReadOnlyList<SessionInfo> List();
    SessionInfo? Get(string sessionId);
    void Upsert(SessionInfo session);
    void Remove(string sessionId);
}
