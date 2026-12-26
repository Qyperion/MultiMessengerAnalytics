using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class FakeCacheService : ICacheService
{
    private readonly Dictionary<(string Id, string Store), object> _entries = [];
    private readonly Dictionary<(string Id, string Store), byte[]> _rawEntries = [];

    public IReadOnlyCollection<(string Id, string Store)> RawKeys => [.. _rawEntries.Keys];
    public int TryGetCalls { get; private set; }
    public int SaveCalls { get; private set; }
    public List<(string Id, object Entry, string Store)> SavedEntries { get; } = [];
    public List<string> DeleteByPrefixStores { get; } = [];
    public List<string> ClearedStores { get; } = [];
    public Task ClearAllFinish { get; init; } = Task.CompletedTask;

    public void Seed(string id, string storeName, object value) => _entries[(id, storeName)] = value;

    public Task<(bool Found, object? Value)> TryGet(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
    {
        TryGetCalls++;
        return Task.FromResult(_entries.TryGetValue((cacheEntryId, storeName), out var value)
            ? (true, (object?)value)
            : (false, null));
    }

    public Task<IReadOnlyList<(string Id, object Entry)>> GetAll(string idPrefix, string storeName, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<(string Id, object Entry)>>(_entries
            .Where(x => x.Key.Store == storeName && x.Key.Id.StartsWith(idPrefix, StringComparison.Ordinal))
            .Select(x => (x.Key.Id, x.Value))
            .ToArray());

    public Task<IReadOnlyList<(string Id, object Entry)>> GetByIds(IReadOnlyList<string> cacheEntryIds, string storeName, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<(string Id, object Entry)>>(cacheEntryIds
            .Where(id => _entries.ContainsKey((id, storeName)))
            .Select(id => (id, _entries[(id, storeName)]))
            .ToArray());

    public Task<bool> Save(string cacheEntryId, object cacheEntry, string storeName, CancellationToken cancellationToken = default)
    {
        SaveCalls++;
        SavedEntries.Add((cacheEntryId, cacheEntry, storeName));
        _entries[(cacheEntryId, storeName)] = cacheEntry;
        return Task.FromResult(true);
    }

    public Task<byte[]?> GetRaw(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        => Task.FromResult(_rawEntries.GetValueOrDefault((cacheEntryId, storeName)));

    public Task<byte[]?> GetRawStrict(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        => GetRaw(cacheEntryId, storeName, cancellationToken);

    public Task<bool> SaveRaw(string cacheEntryId, byte[] data, string storeName, CancellationToken cancellationToken = default)
        => Task.FromResult(SaveRawSync(cacheEntryId, data, storeName));

    public bool SaveRawSync(string cacheEntryId, byte[] data, string storeName)
    {
        _rawEntries[(cacheEntryId, storeName)] = data;
        return true;
    }

    public Task<bool> SaveRawBatch(IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default)
    {
        foreach (var (id, data) in entries)
            _rawEntries[(id, storeName)] = data;
        return Task.FromResult(true);
    }

    public Task<bool> ReplaceRaw(string idPrefix, IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default)
    {
        var replaced = _rawEntries.Keys
            .Where(key => key.Store == storeName && key.Id.StartsWith(idPrefix, StringComparison.Ordinal))
            .ToList();
        foreach (var key in replaced)
            _rawEntries.Remove(key);
        foreach (var (id, data) in entries)
            _rawEntries[(id, storeName)] = data;
        return Task.FromResult(true);
    }

    public Task<bool> Delete(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
    {
        var removed = _entries.Remove((cacheEntryId, storeName));
        return Task.FromResult(removed);
    }

    public Task DeleteByPrefix(string idPrefix, string storeName, CancellationToken cancellationToken = default)
    {
        DeleteByPrefixStores.Add(storeName);
        if (!string.IsNullOrEmpty(idPrefix))
        {
            foreach (var key in KeysUnder(idPrefix, storeName).ToList())
            {
                _entries.Remove(key);
                _rawEntries.Remove(key);
            }
        }
        return Task.CompletedTask;
    }

    public Task ClearAll(string storeName, CancellationToken cancellationToken = default)
    {
        ClearedStores.Add(storeName);
        return ClearAllFinish;
    }

    public Task<IReadOnlyList<(string Id, ByteSize Size)>> GetEntrySizes(string idPrefix, string storeName, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<(string Id, ByteSize Size)>>(KeysUnder(idPrefix, storeName)
            .Select(key => (key.Id, ByteSize.Zero))
            .ToList());

    public Task<IReadOnlyList<string>> GetIds(string idPrefix, string storeName, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>(KeysUnder(idPrefix, storeName)
            .Select(key => key.Id)
            .ToList());

    // A store holds typed and raw rows side by side, as the real one does.
    private IEnumerable<(string Id, string Store)> KeysUnder(string idPrefix, string storeName) =>
        _entries.Keys.Concat(_rawEntries.Keys)
            .Where(key => key.Store == storeName && key.Id.StartsWith(idPrefix, StringComparison.Ordinal));
}
