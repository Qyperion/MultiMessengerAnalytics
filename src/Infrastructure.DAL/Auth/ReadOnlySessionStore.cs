using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Auth;

/// <summary>The accounts as they are stored; every write is dropped, as in
/// <see cref="Caching.Services.ReadOnlyCacheService"/>.</summary>
public sealed class ReadOnlySessionStore(ISessionStore inner) : ISessionStore
{
    public IReadOnlyList<SessionInfo> List() => inner.List();

    public SessionInfo? Get(string sessionId) => inner.Get(sessionId);

    public void Upsert(SessionInfo session)
    {
    }

    public void Remove(string sessionId)
    {
    }
}
