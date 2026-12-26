using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

namespace MultiMessengerAnalytics.Hosting.Services;

public class DataFolder(IStorageSettings storage, IOptions<LoggerOptions> logging) : IDataFolder
{
    private readonly string _logFileName = System.IO.Path.GetFileName(storage.Resolve(logging.Value.LogFilePath));

    public string Path => storage.RootDirectory;

    public virtual bool CanOpen => false;

    public bool HoldsWindowCache => WindowCacheFolder is not null;

    /// <summary>Where, inside the data folder, the host's window keeps its browser profile.</summary>
    protected virtual string? WindowCacheFolder => null;

    public virtual Task OpenAsync() =>
        throw new NotSupportedException("A browser page cannot open a folder on the computer that runs the app.");

    public DataFolderFiles MeasureFiles()
    {
        var folder = new DirectoryInfo(Path);
        if (!folder.Exists)
            return default;

        var files = folder.GetFiles("*", SearchOption.AllDirectories);
        var windowFolder = WindowCacheFolder is { } name
            ? System.IO.Path.Join(folder.FullName, name) + System.IO.Path.DirectorySeparatorChar
            : null;
        var inWindowCache = files.ToLookup(file =>
            windowFolder is not null && file.FullName.StartsWith(windowFolder, StringComparison.OrdinalIgnoreCase));
        var own = inWindowCache[false];
        return new DataFolderFiles(
            Total: SizeOf(files),
            Cache: SizeOf(own.Where(file => BelongsTo(file, storage.CacheDbFileName))),
            Diagnostics: SizeOf(own.Where(file =>
                BelongsTo(file, storage.DiagnosticsDbFileName) || BelongsTo(file, _logFileName))),
            WindowCache: SizeOf(inWindowCache[true]));
    }

    // LiteDB writes through a "-log" file beside its database, and a file log goes on in numbered ones once it is full.
    private static bool BelongsTo(FileInfo file, string fileName) =>
        file.Name.StartsWith(System.IO.Path.GetFileNameWithoutExtension(fileName), StringComparison.OrdinalIgnoreCase);

    private static ByteSize SizeOf(IEnumerable<FileInfo> files) => new(files.Sum(file => file.Length));
}
