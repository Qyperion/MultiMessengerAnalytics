using LiteDB;

using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

internal sealed class TemporaryLiteDatabase : IDisposable
{
    private readonly List<LiteDatabase> _openedDatabases = [];

    private TemporaryLiteDatabase(TemporaryDirectory directory)
    {
        Directory = directory;
        Path = directory.GetFilePath("cache.db");
    }

    private TemporaryDirectory Directory { get; }

    public string Path { get; }

    public static TemporaryLiteDatabase Create()
    {
        return new TemporaryLiteDatabase(TemporaryDirectory.Create());
    }

    /// <summary>A new shared-mode connection per call, as a restarted host opens it; all close on Dispose.</summary>
    public LiteDatabase Open()
    {
        var database = LiteDatabaseProvider.OpenSharedDatabase(Path);
        _openedDatabases.Add(database);
        return database;
    }

    public void Dispose()
    {
        foreach (var database in _openedDatabases)
            database.Dispose();

        Directory.Dispose();
    }
}
