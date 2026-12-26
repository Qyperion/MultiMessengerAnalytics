using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>Confines every member to this session's rows in the store shared by all sessions and accounts.</summary>
public sealed class SessionScopedCacheService(ICacheService inner, string sessionId) : ICacheService
{
    public const string SessionPrefix = "sessions";

    private readonly string _sessionId = string.IsNullOrEmpty(sessionId)
        ? throw new ArgumentException("Session id must be provided", nameof(sessionId))
        : sessionId;

    /// <summary>Over the shared store as <paramref name="user"/>, whose key encrypts the rows: each call in a scope of
    /// its own (<see cref="UserScopedCacheService"/>).</summary>
    public static SessionScopedCacheService Create(IServiceScopeFactory scopeFactory, UserPrincipal? user, string sessionId) =>
        new(new UserScopedCacheService(scopeFactory, user), sessionId);

    public Task<(bool Found, object? Value)> TryGet(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        => inner.TryGet(Scope(cacheEntryId), storeName, cancellationToken);

    public async Task<IReadOnlyList<(string Id, object Entry)>> GetAll(string idPrefix, string storeName, CancellationToken cancellationToken = default)
    {
        var prefix = BuildPrefix(_sessionId);
        var entries = await inner.GetAll(prefix + idPrefix, storeName, cancellationToken).ConfigureAwait(false);
        return entries
            .Select(entry => (entry.Id[prefix.Length..], entry.Entry))
            .ToList();
    }

    public async Task<IReadOnlyList<(string Id, object Entry)>> GetByIds(IReadOnlyList<string> cacheEntryIds, string storeName, CancellationToken cancellationToken = default)
    {
        var prefix = BuildPrefix(_sessionId);
        var entries = await inner.GetByIds([.. cacheEntryIds.Select(Scope)], storeName, cancellationToken).ConfigureAwait(false);
        return entries
            .Select(entry => (entry.Id[prefix.Length..], entry.Entry))
            .ToList();
    }

    public Task<bool> Save(string cacheEntryId, object cacheEntry, string storeName, CancellationToken cancellationToken = default)
        => inner.Save(Scope(cacheEntryId), cacheEntry, storeName, cancellationToken);

    public Task<byte[]?> GetRaw(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        => inner.GetRaw(Scope(cacheEntryId), storeName, cancellationToken);

    public Task<byte[]?> GetRawStrict(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        => inner.GetRawStrict(Scope(cacheEntryId), storeName, cancellationToken);

    public Task<bool> SaveRaw(string cacheEntryId, byte[] data, string storeName, CancellationToken cancellationToken = default)
        => inner.SaveRaw(Scope(cacheEntryId), data, storeName, cancellationToken);

    public bool SaveRawSync(string cacheEntryId, byte[] data, string storeName)
        => inner.SaveRawSync(Scope(cacheEntryId), data, storeName);

    public Task<bool> SaveRawBatch(IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default)
        => inner.SaveRawBatch([.. entries.Select(entry => (Scope(entry.Id), entry.Data))], storeName, cancellationToken);

    public Task<bool> ReplaceRaw(string idPrefix, IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default)
        => inner.ReplaceRaw(Scope(idPrefix), [.. entries.Select(entry => (Scope(entry.Id), entry.Data))], storeName, cancellationToken);

    public Task<bool> Delete(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        => inner.Delete(Scope(cacheEntryId), storeName, cancellationToken);

    public Task DeleteByPrefix(string idPrefix, string storeName, CancellationToken cancellationToken = default)
        => inner.DeleteByPrefix(Scope(idPrefix), storeName, cancellationToken);

    // A raw ClearAll would wipe every other session's and account's rows in the shared store.
    public Task ClearAll(string storeName, CancellationToken cancellationToken = default)
        => inner.DeleteByPrefix(BuildPrefix(_sessionId), storeName, cancellationToken);

    public async Task<IReadOnlyList<(string Id, ByteSize Size)>> GetEntrySizes(string idPrefix, string storeName, CancellationToken cancellationToken = default)
    {
        var prefix = BuildPrefix(_sessionId);
        var sizes = await inner.GetEntrySizes(prefix + idPrefix, storeName, cancellationToken).ConfigureAwait(false);
        return sizes
            .Select(entry => (entry.Id[prefix.Length..], entry.Size))
            .ToList();
    }

    public async Task<IReadOnlyList<string>> GetIds(string idPrefix, string storeName, CancellationToken cancellationToken = default)
    {
        var prefix = BuildPrefix(_sessionId);
        var ids = await inner.GetIds(prefix + idPrefix, storeName, cancellationToken).ConfigureAwait(false);
        return [.. ids.Select(id => id[prefix.Length..])];
    }

    public static string BuildPrefix(string sessionId) => $"{SessionPrefix}:{sessionId}:";

    public const string AnySessionPrefix = SessionPrefix + ":";

    public static string? SessionIdOf(string cacheEntryId)
    {
        if (!cacheEntryId.StartsWith(AnySessionPrefix, StringComparison.Ordinal))
            return null;

        int end = cacheEntryId.IndexOf(':', AnySessionPrefix.Length);
        return end > AnySessionPrefix.Length ? cacheEntryId[AnySessionPrefix.Length..end] : null;
    }

    private string Scope(string cacheEntryId) => BuildPrefix(_sessionId) + cacheEntryId;
}
