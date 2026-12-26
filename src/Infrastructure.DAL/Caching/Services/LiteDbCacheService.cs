using LiteDB;

using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation;

using Serilog;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

/// <summary>Never throws on I/O or (de)serialization failure, only when disposed, and <see cref="GetRawStrict"/> by its
/// contract: a faulty entry must not break a circuit. The database is borrowed and stays open on
/// <see cref="Dispose"/>.</summary>
public class LiteDbCacheService(IDataTransformationManager transformationManager, LiteDatabase sharedDb) : ICacheService, IDisposable
{
    private volatile bool _disposed;

    // Mapped whole before any store uses it: LiteDB shows a type's map to other threads while it still fills it, and an entry
    // read or written through a half-filled one is empty.
    static LiteDbCacheService() => BsonMapper.Global.Entity<CacheRecord>();

    public Task<(bool Found, object? Value)> TryGet(string cacheEntryId, string storeName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guarded<(bool Found, object? Value)>(
            () => Collection(storeName).FindById(cacheEntryId) is { } record ? (true, transformationManager.TransformFromBytes(record.Data)) : (false, null),
            (false, null),
            "Failed to read cache entry '{CacheEntryId}' from store '{StoreName}'", cacheEntryId, storeName));

    public Task<bool> Save(string cacheEntryId, object cacheEntry, string storeName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guarded(
            () =>
            {
                if (cacheEntry is null)
                    return false;

                Collection(storeName).Upsert(ToRecord(cacheEntryId, cacheEntry));
                return true;
            },
            false,
            "Failed to save cache entry '{CacheEntryId}' to store '{StoreName}'", cacheEntryId, storeName));

    public Task<IReadOnlyList<(string Id, object Entry)>> GetAll(string idPrefix, string storeName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guarded<IReadOnlyList<(string Id, object Entry)>>(
            () => [.. FindByIdPrefix(idPrefix, storeName).Select(ReadEntry)],
            [],
            "Failed to read all cache entries from store '{StoreName}'", storeName));

    public Task<IReadOnlyList<(string Id, object Entry)>> GetByIds(IReadOnlyList<string> cacheEntryIds, string storeName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guarded<IReadOnlyList<(string Id, object Entry)>>(
            () =>
            {
                var collection = Collection(storeName);
                return [.. cacheEntryIds.Select(id => collection.FindById(id)).OfType<CacheRecord>().Select(ReadEntry)];
            },
            [],
            "Failed to read cache entries by id from store '{StoreName}'", storeName));

    private (string Id, object Entry) ReadEntry(CacheRecord record)
    {
        try
        {
            return (record.Id, transformationManager.TransformFromBytes(record.Data));
        }
        catch
        {
            // Another format version or another session's key: the Cache page still lists the entry by its bytes.
            return (record.Id, record.Data);
        }
    }

    public Task<byte[]?> GetRaw(string cacheEntryId, string storeName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guarded<byte[]?>(
            () => Collection(storeName).FindById(cacheEntryId) is { } record ? transformationManager.TransformFromBytes(record.Data) as byte[] : null,
            null,
            "Failed to read raw cache entry '{CacheEntryId}' from store '{StoreName}'", cacheEntryId, storeName));

    public Task<byte[]?> GetRawStrict(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (Collection(storeName).FindById(cacheEntryId) is not { } record)
            return Task.FromResult<byte[]?>(null);

        return Task.FromResult<byte[]?>(transformationManager.TransformFromBytes(record.Data) as byte[]
            ?? throw new InvalidDataException($"Cache entry '{cacheEntryId}' of store '{storeName}' holds no raw bytes."));
    }

    public Task<bool> SaveRaw(string cacheEntryId, byte[] data, string storeName, CancellationToken cancellationToken = default)
        => Task.FromResult(SaveRawSync(cacheEntryId, data, storeName));

    public bool SaveRawSync(string cacheEntryId, byte[] data, string storeName) =>
        Guarded(
            () =>
            {
                if (data is null)
                    return false;

                Collection(storeName).Upsert(ToRecord(cacheEntryId, data));
                return true;
            },
            false,
            "Failed to save raw cache entry '{CacheEntryId}' to store '{StoreName}'", cacheEntryId, storeName);

    public Task<bool> SaveRawBatch(IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guarded(
            () =>
            {
                if (entries.Any(entry => entry.Data is null))
                    return false;

                if (entries.Count == 0)
                    return true;

                var records = entries.Select(entry => ToRecord(entry.Id, entry.Data)).ToList();

                // LiteDB runs a multi-document upsert as one transaction.
                Collection(storeName).Upsert(records);
                return true;
            },
            false,
            "Failed to save {Count} raw cache entries from '{CacheEntryId}' on to store '{StoreName}'",
            entries.Count, entries.Count > 0 ? entries[0].Id : null, storeName));

    public Task<bool> ReplaceRaw(string idPrefix, IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guarded(
            () =>
            {
                if (string.IsNullOrEmpty(idPrefix)
                    || entries.Any(entry => entry.Data is null || !entry.Id.StartsWith(idPrefix, StringComparison.Ordinal)))
                    return false;

                var records = entries.Select(entry => ToRecord(entry.Id, entry.Data)).ToList();
                var collection = Collection(storeName);

                if (!sharedDb.BeginTrans())
                    throw new InvalidOperationException("Another transaction is already open on this thread.");

                try
                {
                    collection.DeleteMany(record => record.Id.StartsWith(idPrefix));
                    foreach (var record in records)
                        collection.Insert(record);
                    sharedDb.Commit();
                }
                catch
                {
                    sharedDb.Rollback();
                    throw;
                }

                return true;
            },
            false,
            "Failed to replace the cache entries with prefix '{IdPrefix}' in store '{StoreName}'", idPrefix, storeName));

    public Task<bool> Delete(string cacheEntryId, string storeName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guarded(
            () => !string.IsNullOrEmpty(cacheEntryId) && Collection(storeName).Delete(cacheEntryId),
            false,
            "Failed to delete cache entry '{CacheEntryId}' from store '{StoreName}'", cacheEntryId, storeName));

    public Task DeleteByPrefix(string idPrefix, string storeName, CancellationToken cancellationToken = default)
    {
        Guarded(
            () =>
            {
                if (!string.IsNullOrEmpty(idPrefix))
                    Collection(storeName).DeleteMany(record => record.Id.StartsWith(idPrefix));
            },
            "Failed to delete cache entries with prefix '{IdPrefix}' from store '{StoreName}'", idPrefix, storeName);
        return Task.CompletedTask;
    }

    public Task ClearAll(string storeName, CancellationToken cancellationToken = default)
    {
        Guarded(() => Collection(storeName).DeleteAll(), "Failed to clear cache store '{StoreName}'", storeName);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<(string Id, ByteSize Size)>> GetEntrySizes(string idPrefix, string storeName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guarded<IReadOnlyList<(string Id, ByteSize Size)>>(
            () => [.. FindByIdPrefix(idPrefix, storeName).Select(record => (record.Id, new ByteSize(record.Data?.Length ?? 0)))],
            [],
            "Failed to read cache entry sizes from store '{StoreName}'", storeName));

    public Task<IReadOnlyList<string>> GetIds(string idPrefix, string storeName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guarded<IReadOnlyList<string>>(
            () =>
            {
                // A filter and a projection on the id alone let LiteDB answer from the id index without loading an entry.
                var query = Collection(storeName).Query();
                if (!string.IsNullOrEmpty(idPrefix))
                    query = query.Where(Query.StartsWith("_id", idPrefix));
                return query.Select(record => record.Id).ToList();
            },
            [],
            "Failed to read cache entry ids from store '{StoreName}'", storeName));

    // LiteDB's StartsWith refuses an empty prefix; the id-index filter never loads other sessions' rows.
    private IEnumerable<CacheRecord> FindByIdPrefix(string idPrefix, string storeName)
    {
        var collection = Collection(storeName);
        return string.IsNullOrEmpty(idPrefix) ? collection.FindAll() : collection.Find(Query.StartsWith("_id", idPrefix));
    }

    private ILiteCollection<CacheRecord> Collection(string storeName) => sharedDb.GetCollection<CacheRecord>(storeName);

    private CacheRecord ToRecord(string cacheEntryId, object cacheEntry) =>
        new() { Id = cacheEntryId, Data = transformationManager.TransformToBytes(cacheEntry) };

    /// <summary>Disposal throws, before any check of the arguments; every other failure is logged and answered with
    /// <paramref name="fallback"/>.</summary>
    private T Guarded<T>(Func<T> operation, T fallback, string failureTemplate, params object?[] values)
    {
        ThrowIfDisposed();

        try
        {
            return operation();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, failureTemplate, values);
            return fallback;
        }
    }

    private void Guarded(Action operation, string failureTemplate, params object?[] values) =>
        Guarded(() =>
        {
            operation();
            return true;
        }, false, failureTemplate, values);

    public void Dispose()
    {
        _disposed = true;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, typeof(LiteDbCacheService));
    }

    private class CacheRecord
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        public byte[] Data { get; set; } = [];
    }
}
