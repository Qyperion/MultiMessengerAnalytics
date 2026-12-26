using MultiMessengerAnalytics.Domain;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

public interface ICacheService
{
    /// <summary>Lookup errors surface as a miss, <c>(false, null)</c>.</summary>
    Task<(bool Found, object? Value)> TryGet(string cacheEntryId, string storeName, CancellationToken cancellationToken = default);

    /// <summary>An empty prefix reads all; a scoping wrapper returns only its own entries, scope stripped.</summary>
    Task<IReadOnlyList<(string Id, object Entry)>> GetAll(string idPrefix, string storeName, CancellationToken cancellationToken = default);

    /// <summary>In the given order; a missing id is skipped. Each entry under an unseen salt costs a key derivation, so
    /// a page of a large store should read only its own rows.</summary>
    Task<IReadOnlyList<(string Id, object Entry)>> GetByIds(IReadOnlyList<string> cacheEntryIds, string storeName, CancellationToken cancellationToken = default);

    Task<bool> Save(string cacheEntryId, object cacheEntry, string storeName, CancellationToken cancellationToken = default);

    /// <summary>Raw for callers only: on disk it still goes through the encrypting pipeline.</summary>
    Task<byte[]?> GetRaw(string cacheEntryId, string storeName, CancellationToken cancellationToken = default);

    /// <summary>As <see cref="GetRaw"/>, but only an entry that is not there reads as null: one that cannot be read,
    /// decrypted or is not raw bytes throws, for a store where a lost row must not pass for a missing one.</summary>
    Task<byte[]?> GetRawStrict(string cacheEntryId, string storeName, CancellationToken cancellationToken = default);

    Task<bool> SaveRaw(string cacheEntryId, byte[] data, string storeName, CancellationToken cancellationToken = default);

    /// <summary>For WTelegram session-stream callbacks, which run on worker threads where awaiting is unsafe.</summary>
    bool SaveRawSync(string cacheEntryId, byte[] data, string storeName);

    /// <summary>All or nothing, in one transaction: every row is added or overwritten, or none is. A transaction per
    /// row costs a file open and a flush each, which thousands of rows cannot afford.</summary>
    Task<bool> SaveRawBatch(IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default);

    /// <summary>All or nothing: the rows under the prefix give way to the given ones, or the store stays as it was.
    /// Every id sits under the prefix, and an empty prefix is refused, as in <see cref="DeleteByPrefix"/>; a scoping
    /// wrapper takes both inside its scope, so there an empty prefix means all of its own rows.</summary>
    Task<bool> ReplaceRaw(string idPrefix, IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default);

    Task<bool> Delete(string cacheEntryId, string storeName, CancellationToken cancellationToken = default);

    /// <summary>An empty prefix is a no-op, not a whole-store delete: that is <see cref="ClearAll"/>.</summary>
    Task DeleteByPrefix(string idPrefix, string storeName, CancellationToken cancellationToken = default);

    Task ClearAll(string storeName, CancellationToken cancellationToken = default);

    /// <summary>Read without decrypting; a scoping wrapper returns only its own entries, scope stripped.</summary>
    Task<IReadOnlyList<(string Id, ByteSize Size)>> GetEntrySizes(string idPrefix, string storeName, CancellationToken cancellationToken = default);

    /// <summary>Off the id index alone; a scoping wrapper returns only its own ids, scope stripped.</summary>
    Task<IReadOnlyList<string>> GetIds(string idPrefix, string storeName, CancellationToken cancellationToken = default);
}
