using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

using Serilog;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>
/// Writes only while the session exists: the other host's provider can outlive a session deleted here and would write
/// a row encrypted with the session's lost key, which nothing could ever read or delete.
/// </summary>
public sealed class SessionBoundProviderCache(IConversationProviderCache inner, ISessionStore sessions, string sessionId) : IConversationProviderCache
{
    public Task<byte[]?> GetAuth(string key) => inner.GetAuth(key);

    public Task SetAuth(string key, byte[] bytes) => SessionExists() ? inner.SetAuth(key, bytes) : Task.CompletedTask;

    public void SetAuthSync(string key, byte[] bytes)
    {
        if (SessionExists())
            inner.SetAuthSync(key, bytes);
    }

    public Task<byte[]?> GetData(string key, CancellationToken cancellationToken = default) => inner.GetData(key, cancellationToken);

    public Task<bool> SetData(IReadOnlyList<(string Key, byte[] Bytes)> rows, CancellationToken cancellationToken = default) =>
        SessionExists() ? inner.SetData(rows, cancellationToken) : Task.FromResult(false);

    public Task<IReadOnlyList<string>> GetDataKeys(string keyPrefix, CancellationToken cancellationToken = default) =>
        inner.GetDataKeys(keyPrefix, cancellationToken);

    public Task DeleteData(string keyPrefix, CancellationToken cancellationToken = default) => inner.DeleteData(keyPrefix, cancellationToken);

    private bool SessionExists()
    {
        if (sessions.Get(sessionId) is not null)
            return true;

        Log.Debug("Dropped a provider write of session {SessionId}, which no longer exists", sessionId);
        return false;
    }
}
