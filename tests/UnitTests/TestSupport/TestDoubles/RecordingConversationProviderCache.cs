using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class RecordingConversationProviderCache : IConversationProviderCache
{
    private readonly Dictionary<string, byte[]> _auth = [];
    private readonly SortedDictionary<string, byte[]> _data = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, byte[]> Data => _data;

    /// <summary>Every data write in order, a rewrite of a row included.</summary>
    public List<string> DataWrites { get; } = [];

    /// <summary>How many rows each stored batch held, in order.</summary>
    public List<int> DataBatchSizes { get; } = [];

    /// <summary>Runs for every row of a batch before any of them is stored; throwing here stops the whole batch.</summary>
    public Action<string>? BeforeDataWrite { get; set; }

    /// <summary>The key whose batch the store turns down, as a full disk would.</summary>
    public string? RefusedDataKey { get; set; }

    /// <summary>Runs before every data read; throwing here fails the read, as a row the store cannot read or decrypt
    /// would.</summary>
    public Action<string>? BeforeDataRead { get; set; }

    /// <summary>Asked by every data read after <see cref="BeforeDataRead"/>: true answers the read as if the row were
    /// not there, while it stays.</summary>
    public Func<string, bool>? HidesData { get; set; }

    /// <summary>Runs before every deletion by a key prefix; throwing here leaves the rows in place.</summary>
    public Action<string>? BeforeDataDelete { get; set; }

    /// <summary>Asked by every listing of keys: true leaves the key out of the list, while its row stays and reads.</summary>
    public Func<string, bool>? LeavesOutOfKeys { get; set; }

    public Task<byte[]?> GetAuth(string key) => Task.FromResult(_auth.GetValueOrDefault(key));

    public Task SetAuth(string key, byte[] bytes)
    {
        SetAuthSync(key, bytes);
        return Task.CompletedTask;
    }

    public void SetAuthSync(string key, byte[] bytes) => _auth[key] = bytes;

    public Task<byte[]?> GetData(string key, CancellationToken cancellationToken = default)
    {
        BeforeDataRead?.Invoke(key);
        return Task.FromResult(HidesData?.Invoke(key) == true ? null : _data.GetValueOrDefault(key));
    }

    public Task<bool> SetData(IReadOnlyList<(string Key, byte[] Bytes)> rows, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var (key, _) in rows)
            BeforeDataWrite?.Invoke(key);

        if (rows.Any(row => row.Key == RefusedDataKey))
            return Task.FromResult(false);

        foreach (var (key, bytes) in rows)
        {
            DataWrites.Add(key);
            _data[key] = bytes;
        }

        DataBatchSizes.Add(rows.Count);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<string>> GetDataKeys(string keyPrefix, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>(
            [.. _data.Keys.Where(key => key.StartsWith(keyPrefix, StringComparison.Ordinal) && LeavesOutOfKeys?.Invoke(key) != true)]);

    public Task DeleteData(string keyPrefix, CancellationToken cancellationToken = default)
    {
        BeforeDataDelete?.Invoke(keyPrefix);
        if (keyPrefix.Length > 0)
        {
            foreach (var key in _data.Keys.Where(key => key.StartsWith(keyPrefix, StringComparison.Ordinal)).ToList())
                _data.Remove(key);
        }

        return Task.CompletedTask;
    }
}
