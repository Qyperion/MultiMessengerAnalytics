using LiteDB;

using System.Collections.Concurrent;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

/// <summary>One instance per path spares each operation the open cost; Shared mode still serializes every operation
/// through LiteDB's cross-process mutex, so both hosts may share a file.</summary>
public sealed class LiteDatabaseProvider : IDisposable
{
    private readonly ConcurrentDictionary<string, Lazy<LiteDatabase>> _databases = new();
    private volatile bool _disposed;

    public LiteDatabase Get(string databasePath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return _databases
            .GetOrAdd(databasePath, path => new Lazy<LiteDatabase>(() => OpenSharedDatabase(path)))
            .Value;
    }

    /// <summary>Shared mode on purpose: the only one LiteDB v5 keeps safe across threads and both hosts.</summary>
    /// <param name="mapper">Null for <see cref="BsonMapper.Global"/>.</param>
    public static LiteDatabase OpenSharedDatabase(string databasePath, BsonMapper? mapper = null)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        return new LiteDatabase(new ConnectionString
        {
            Filename = databasePath,
            Connection = ConnectionType.Shared,
        }, mapper);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        foreach (var database in _databases.Values)
        {
            if (database.IsValueCreated)
                database.Value.Dispose();
        }

        _databases.Clear();
    }
}
