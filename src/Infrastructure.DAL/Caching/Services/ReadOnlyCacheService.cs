using MultiMessengerAnalytics.Domain;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

/// <summary>Reads what is stored and drops every write without a sound: the demo's visitors share one store, so an
/// action its pages forgot to leave out must change nothing, and an error would tell a visitor about nothing they can
/// help.</summary>
public sealed class ReadOnlyCacheService(ICacheService inner) : ICacheService, IDisposable
{
    private static readonly Task<bool> NotWritten = Task.FromResult(false);

    public Task<(bool Found, object? Value)> TryGet(string cacheEntryId, string storeName, CancellationToken cancellationToken = default) =>
        inner.TryGet(cacheEntryId, storeName, cancellationToken);

    public Task<IReadOnlyList<(string Id, object Entry)>> GetAll(string idPrefix, string storeName, CancellationToken cancellationToken = default) =>
        inner.GetAll(idPrefix, storeName, cancellationToken);

    public Task<IReadOnlyList<(string Id, object Entry)>> GetByIds(IReadOnlyList<string> cacheEntryIds, string storeName, CancellationToken cancellationToken = default) =>
        inner.GetByIds(cacheEntryIds, storeName, cancellationToken);

    public Task<byte[]?> GetRaw(string cacheEntryId, string storeName, CancellationToken cancellationToken = default) =>
        inner.GetRaw(cacheEntryId, storeName, cancellationToken);

    public Task<byte[]?> GetRawStrict(string cacheEntryId, string storeName, CancellationToken cancellationToken = default) =>
        inner.GetRawStrict(cacheEntryId, storeName, cancellationToken);

    public Task<IReadOnlyList<(string Id, ByteSize Size)>> GetEntrySizes(string idPrefix, string storeName, CancellationToken cancellationToken = default) =>
        inner.GetEntrySizes(idPrefix, storeName, cancellationToken);

    public Task<IReadOnlyList<string>> GetIds(string idPrefix, string storeName, CancellationToken cancellationToken = default) =>
        inner.GetIds(idPrefix, storeName, cancellationToken);

    public Task<bool> Save(string cacheEntryId, object cacheEntry, string storeName, CancellationToken cancellationToken = default) => NotWritten;

    public Task<bool> SaveRaw(string cacheEntryId, byte[] data, string storeName, CancellationToken cancellationToken = default) => NotWritten;

    public bool SaveRawSync(string cacheEntryId, byte[] data, string storeName) => false;

    public Task<bool> SaveRawBatch(IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default) => NotWritten;

    public Task<bool> ReplaceRaw(string idPrefix, IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default) => NotWritten;

    public Task<bool> Delete(string cacheEntryId, string storeName, CancellationToken cancellationToken = default) => NotWritten;

    public Task DeleteByPrefix(string idPrefix, string storeName, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task ClearAll(string storeName, CancellationToken cancellationToken = default) => Task.CompletedTask;

    // The container disposes only what it made itself, which is this wrapper.
    public void Dispose() => (inner as IDisposable)?.Dispose();
}
